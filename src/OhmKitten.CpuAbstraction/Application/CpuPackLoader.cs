using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>Resolves authored packs: chain resolution, delta application, schema validation, and subset-default assignment. Stateless and thread-safe.</summary>
internal sealed class CpuPackLoader : ICpuPackLoader
{
    public PackLoadResult Resolve(CpuPack pack, IReadOnlyList<CpuPack> searchPath)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(searchPath);

        var diagnostics = new List<Diagnostic>();

        if (!pack.PackId.IsValid || !pack.OwnSubset.IsValid)
        {
            diagnostics.Add(Schema("The pack identifier or own subset is blank."));
            return new PackLoadResult(null, diagnostics);
        }

        if (pack.FormatVersion != CpuPackFormatVersion.Current)
        {
            return new PackLoadResult(null, new[]
            {
                Single(
                    PackDiagnosticCodes.UnsupportedFormat,
                    string.Concat(
                        "Pack '",
                        pack.PackId.Value,
                        "' uses format ",
                        pack.FormatVersion.ToString(CultureInfo.InvariantCulture),
                        "; this contract reads ",
                        CpuPackFormatVersion.Current.ToString(CultureInfo.InvariantCulture),
                        ".")),
            });
        }

        if (!TryBuildChain(pack, searchPath, diagnostics, out var chain) || !ValidateShapes(chain!, diagnostics))
        {
            return new PackLoadResult(null, diagnostics);
        }

        var merged = Merge(chain!, diagnostics);
        if (merged is null)
        {
            return new PackLoadResult(null, diagnostics);
        }

        ValidateReferences(merged, diagnostics);
        ValidateIndistinguishablePatterns(merged, diagnostics);
        ValidateSynthesisCycles(merged, diagnostics);
        ValidateKit(pack, diagnostics);

        if (diagnostics.Count > 0)
        {
            return new PackLoadResult(null, diagnostics);
        }

        var provenance = new CpuPackId[chain!.Count];
        for (var index = 0; index < chain.Count; index++)
        {
            provenance[index] = chain[index].PackId;
        }

        return new PackLoadResult(
            new ResolvedCpuPack(
                pack.PackId,
                provenance,
                pack.OwnSubset,
                merged.AddressModel!,
                merged.Registers,
                merged.ConditionCodes,
                merged.Subsets,
                merged.Modes,
                merged.Instructions,
                merged.StateVariables,
                merged.Transitions,
                merged.OptimizationRules,
                merged.BranchRules,
                merged.LoweringRules,
                merged.Diagnostics,
                merged.Mappings,
                merged.ExtendedNotations,
                pack.VerificationKit,
                merged.MultiOperandMnemonics,
                merged.ChainedThreeOperandRules),
            diagnostics);
    }

    private static bool TryBuildChain(
        CpuPack leaf,
        IReadOnlyList<CpuPack> searchPath,
        List<Diagnostic> diagnostics,
        out List<CpuPack>? chain)
    {
        chain = new List<CpuPack> { leaf };

        var current = leaf;
        while (current.BasePackId.HasValue)
        {
            var wanted = current.BasePackId.Value;
            CpuPack? next = null;
            for (var index = 0; index < searchPath.Count; index++)
            {
                var candidate = searchPath[index];
                if (candidate is not null && candidate.PackId.Equals(wanted))
                {
                    next = candidate;
                    break;
                }
            }

            if (next is null)
            {
                diagnostics.Add(Single(
                    PackDiagnosticCodes.UnresolvedBase,
                    string.Concat(
                        "Pack '",
                        current.PackId.Value,
                        "' needs base pack '",
                        wanted.Value,
                        "', which is not on the search path.")));
                chain = null;
                return false;
            }

            if (next.FormatVersion != CpuPackFormatVersion.Current)
            {
                diagnostics.Add(Single(
                    PackDiagnosticCodes.UnsupportedFormat,
                    string.Concat(
                        "Base pack '",
                        next.PackId.Value,
                        "' uses format ",
                        next.FormatVersion.ToString(CultureInfo.InvariantCulture),
                        "; this contract reads ",
                        CpuPackFormatVersion.Current.ToString(CultureInfo.InvariantCulture),
                        ".")));
                chain = null;
                return false;
            }

            for (var index = 0; index < chain.Count; index++)
            {
                if (chain[index].PackId.Equals(next.PackId))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Pack '",
                        next.PackId.Value,
                        "' inherits from itself through the chain.")));
                    chain = null;
                    return false;
                }
            }

            chain.Add(next);
            current = next;
        }

        chain.Reverse();
        return true;
    }

    private static bool ValidateShapes(List<CpuPack> chain, List<Diagnostic> diagnostics)
    {
        var clean = true;

        for (var index = 0; index < chain.Count; index++)
        {
            var pack = chain[index];
            var isRoot = index == 0;

            if (!pack.PackId.IsValid || !pack.OwnSubset.IsValid)
            {
                diagnostics.Add(Schema("One chain pack has a blank identifier or own subset."));
                clean = false;
                continue;
            }

            if (isRoot)
            {
                if (pack.Delta.Count > 0)
                {
                    diagnostics.Add(Schema(At(pack, "a root pack carries full definitions, not a delta.")));
                    clean = false;
                }

                if (pack.AddressModel is null || !pack.AddressModel.IsValid)
                {
                    diagnostics.Add(Schema(At(pack, "a root pack needs a valid address model.")));
                    clean = false;
                }

                clean &= ValidateMembers(pack, diagnostics);
            }
            else
            {
                if (pack.AddressModel is not null
                    || pack.Registers.Count > 0
                    || pack.ConditionCodes.Count > 0
                    || pack.Subsets.Count > 0
                    || pack.AddressingModes.Count > 0
                    || pack.Instructions.Count > 0
                    || pack.StateVariables.Count > 0
                    || pack.StateTransitions.Count > 0
                    || pack.OptimizationRules.Count > 0
                    || pack.BranchRules.Count > 0
                    || pack.LoweringRules.Count > 0
                    || pack.Diagnostics.Count > 0
                    || pack.DialectMappings.Count > 0
                    || pack.ExtendedNotations.Count > 0
                    || pack.MultiOperandMnemonics.Count > 0
                    || pack.ChainedThreeOperandRules.Count > 0)
                {
                    diagnostics.Add(Schema(At(pack, "a derived pack carries only a delta plus its verification kit.")));
                    clean = false;
                }

                for (var item = 0; item < pack.Delta.Count; item++)
                {
                    if (pack.Delta[item] is null || !pack.Delta[item].IsValid)
                    {
                        diagnostics.Add(Schema(At(
                            pack,
                            string.Concat("delta item ", item.ToString(CultureInfo.InvariantCulture), " is malformed."))));
                        clean = false;
                    }
                }
            }
        }

        return clean;
    }

    private static bool ValidateMembers(CpuPack pack, List<Diagnostic> diagnostics)
    {
        var clean = true;

        clean &= ValidateList(pack, diagnostics, "register", pack.Registers.Count, i => pack.Registers[i] is not null && pack.Registers[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "condition code", pack.ConditionCodes.Count, i => pack.ConditionCodes[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "subset", pack.Subsets.Count, i => pack.Subsets[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "addressing mode", pack.AddressingModes.Count, i => pack.AddressingModes[i] is not null && pack.AddressingModes[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "instruction", pack.Instructions.Count, i => pack.Instructions[i] is not null && pack.Instructions[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "state variable", pack.StateVariables.Count, i => pack.StateVariables[i] is not null && pack.StateVariables[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "state transition", pack.StateTransitions.Count, i => pack.StateTransitions[i] is not null && pack.StateTransitions[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "optimization rule", pack.OptimizationRules.Count, i => pack.OptimizationRules[i] is not null && pack.OptimizationRules[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "branch rule", pack.BranchRules.Count, i => pack.BranchRules[i] is not null && pack.BranchRules[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "lowering rule", pack.LoweringRules.Count, i => pack.LoweringRules[i] is not null && pack.LoweringRules[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "diagnostic", pack.Diagnostics.Count, i => pack.Diagnostics[i] is not null && pack.Diagnostics[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "dialect mapping", pack.DialectMappings.Count, i => pack.DialectMappings[i] is not null && pack.DialectMappings[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "extended notation rule", pack.ExtendedNotations.Count, i => pack.ExtendedNotations[i] is not null && pack.ExtendedNotations[i].IsValid);
        clean &= ValidateList(pack, diagnostics, "multi-operand mnemonic", pack.MultiOperandMnemonics.Count, i => !string.IsNullOrWhiteSpace(pack.MultiOperandMnemonics[i]));
        clean &= ValidateList(pack, diagnostics, "chained three-operand rule", pack.ChainedThreeOperandRules.Count, i => pack.ChainedThreeOperandRules[i] is not null && pack.ChainedThreeOperandRules[i].IsValid);

        return clean;
    }

    private static bool ValidateList(CpuPack pack, List<Diagnostic> diagnostics, string table, int count, Func<int, bool> valid)
    {
        var clean = true;
        for (var index = 0; index < count; index++)
        {
            if (!valid(index))
            {
                diagnostics.Add(Schema(At(
                    pack,
                    string.Concat(table, " ", index.ToString(CultureInfo.InvariantCulture), " is malformed."))));
                clean = false;
            }
        }

        return clean;
    }

    private static MergedPack? Merge(List<CpuPack> chain, List<Diagnostic> diagnostics)
    {
        var root = chain[0];
        var merged = new MergedPack(root.AddressModel!);
        var clean = true;

        for (var index = 0; index < root.Registers.Count; index++)
        {
            clean &= merged.AddRegister(root.Registers[index], root, diagnostics);
        }

        for (var index = 0; index < root.ConditionCodes.Count; index++)
        {
            merged.ConditionCodes.Add(root.ConditionCodes[index]);
        }

        for (var index = 0; index < chain.Count; index++)
        {
            clean &= merged.AddSubset(chain[index].OwnSubset, chain[index], diagnostics);
        }

        for (var index = 0; index < root.Subsets.Count; index++)
        {
            clean &= merged.AddSubset(root.Subsets[index], root, diagnostics);
        }

        for (var index = 0; index < root.AddressingModes.Count; index++)
        {
            clean &= merged.AddMode(root.AddressingModes[index], root, diagnostics);
        }

        for (var index = 0; index < root.Instructions.Count; index++)
        {
            merged.SeedRootInstruction(root.Instructions[index]);
        }

        for (var index = 0; index < root.StateVariables.Count; index++)
        {
            clean &= merged.AddStateVariable(root.StateVariables[index], root, diagnostics);
        }

        for (var index = 0; index < root.StateTransitions.Count; index++)
        {
            clean &= merged.AddTransition(root.StateTransitions[index], root, diagnostics);
        }

        for (var index = 0; index < root.OptimizationRules.Count; index++)
        {
            clean &= merged.AddOptimizationRule(root.OptimizationRules[index], root, diagnostics);
        }

        for (var index = 0; index < root.BranchRules.Count; index++)
        {
            clean &= merged.AddBranchRule(root.BranchRules[index], root, diagnostics);
        }

        for (var index = 0; index < root.LoweringRules.Count; index++)
        {
            clean &= merged.AddLoweringRule(root.LoweringRules[index], root, diagnostics);
        }

        for (var index = 0; index < root.Diagnostics.Count; index++)
        {
            clean &= merged.AddDiagnostic(root.Diagnostics[index], root, diagnostics);
        }

        for (var index = 0; index < root.DialectMappings.Count; index++)
        {
            clean &= merged.AddMapping(root.DialectMappings[index], root, diagnostics);
        }

        for (var index = 0; index < root.ExtendedNotations.Count; index++)
        {
            clean &= merged.AddExtendedNotation(root.ExtendedNotations[index], root, diagnostics);
        }

        for (var index = 0; index < root.MultiOperandMnemonics.Count; index++)
        {
            clean &= merged.AddMultiOperandMnemonic(root.MultiOperandMnemonics[index], root, diagnostics);
        }

        for (var index = 0; index < root.ChainedThreeOperandRules.Count; index++)
        {
            clean &= merged.AddChainedThreeOperandRule(root.ChainedThreeOperandRules[index], root, diagnostics);
        }

        for (var level = 1; level < chain.Count; level++)
        {
            var pack = chain[level];
            for (var item = 0; item < pack.Delta.Count; item++)
            {
                clean &= merged.ApplyDelta(pack.Delta[item], pack, diagnostics);
            }
        }

        if (!clean)
        {
            return null;
        }

        clean &= merged.AssignSubsetDefaults(diagnostics);
        return clean ? merged : null;
    }

    private static void ValidateReferences(MergedPack merged, List<Diagnostic> diagnostics)
    {
        for (var index = 0; index < merged.Instructions.Count; index++)
        {
            ValidateInstruction(merged, merged.Instructions[index], diagnostics);
        }

        for (var index = 0; index < merged.OptimizationRules.Count; index++)
        {
            ValidateOptimizationRule(merged, merged.OptimizationRules[index], diagnostics);
        }

        for (var index = 0; index < merged.BranchRules.Count; index++)
        {
            var rule = merged.BranchRules[index];
            if (rule.OutOfRange == BranchOutOfRangeAction.Fallback
                && !BranchKindExists(merged.BranchRules, rule.FallbackBranchKind!))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Branch rule '", rule.BranchKind, "' falls back to unknown branch kind '", rule.FallbackBranchKind, "'.")));
            }
        }

        for (var index = 0; index < merged.LoweringRules.Count; index++)
        {
            ValidateLoweringRule(merged, merged.LoweringRules[index], diagnostics);
        }

        for (var index = 0; index < merged.Transitions.Count; index++)
        {
            var transition = merged.Transitions[index];
            if (!MergedPack.TryFindStateVariable(merged.StateVariables, transition.VariableName, out var variable))
            {
                diagnostics.Add(Schema(string.Concat(
                    "State transition on '", transition.TriggerMnemonic, "' sets unknown variable '", transition.VariableName, "'.")));
            }
            else if (!MergedPack.ValueKnown(variable!, transition.NewValue))
            {
                diagnostics.Add(Schema(string.Concat(
                    "State transition on '", transition.TriggerMnemonic, "' sets '", transition.VariableName, "' to unknown value '", transition.NewValue, "'.")));
            }
        }

        for (var index = 0; index < merged.Mappings.Count; index++)
        {
            var mapping = merged.Mappings[index];
            if (!MergedPack.MnemonicExists(merged.Instructions, mapping.CanonicalMnemonic))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Dialect spelling '", mapping.Spelling, "' maps to unknown mnemonic '", mapping.CanonicalMnemonic, "'.")));
            }
        }

        for (var index = 0; index < merged.ExtendedNotations.Count; index++)
        {
            var rule = merged.ExtendedNotations[index];
            if (!MergedPack.MnemonicExists(merged.Instructions, rule.TargetMnemonic))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Extended notation '", SeparatorText(rule.Separator), "' targets unknown mnemonic '", rule.TargetMnemonic, "'.")));
            }
        }

        for (var index = 0; index < merged.MultiOperandMnemonics.Count; index++)
        {
            var mnemonic = merged.MultiOperandMnemonics[index];
            if (!MergedPack.MnemonicExists(merged.Instructions, mnemonic))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Multi-operand mnemonic '", mnemonic, "' is not defined in instructions.")));
            }
        }

        for (var index = 0; index < merged.ChainedThreeOperandRules.Count; index++)
        {
            var rule = merged.ChainedThreeOperandRules[index];
            if (!MergedPack.MnemonicExists(merged.Instructions, rule.TargetMnemonic))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Chained three-operand rule targets unknown mnemonic '", rule.TargetMnemonic, "'.")));
            }

            for (var p = 0; p < rule.PivotRegisters.Count; p++)
            {
                if (!MergedPack.RegisterKnown(merged.Registers, rule.PivotRegisters[p]))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Chained three-operand rule for '", rule.TargetMnemonic,
                        "' names unknown pivot register '", rule.PivotRegisters[p], "'.")));
                }
            }
        }
    }

    private static void ValidateOptimizationRule(MergedPack merged, NotationOptimizationRule rule, List<Diagnostic> diagnostics)
    {
        // Every check below mirrors what the encoder needs to fire the rule:
        // a rule failing any of them could never rewrite, so pack authors
        // hear it at load time instead of shipping a dead rule (kk OHM-0022).
        if (!MergedPack.TryFindInstruction(merged.Instructions, rule.Trigger, out var trigger))
        {
            diagnostics.Add(Schema(string.Concat(
                "Optimization rule '", rule.Name, "' triggers on unknown instruction '", rule.Trigger.ToString(), "'.")));
        }

        if (rule.ReplacementExpansion is not null)
        {
            if (trigger is not null)
            {
                for (var step = 0; step < rule.ReplacementExpansion.Steps.Count; step++)
                {
                    ValidateSynthesisStep(merged, trigger, rule.ReplacementExpansion.Steps[step], diagnostics);
                }
            }

            return;
        }

        if (!MergedPack.TryFindInstruction(merged.Instructions, rule.Replacement, out var replacement))
        {
            diagnostics.Add(Schema(string.Concat(
                "Optimization rule '", rule.Name, "' replaces with unknown instruction '", rule.Replacement.ToString(), "'.")));
        }

        if (trigger is not null)
        {
            if (rule.TriggerOperandIndex >= trigger.Operands.Count)
            {
                diagnostics.Add(Schema(string.Concat(
                    "Optimization rule '", rule.Name, "' triggers on missing operand ",
                    rule.TriggerOperandIndex.ToString(CultureInfo.InvariantCulture),
                    " of '", rule.Trigger.ToString(), "'.")));
            }
            else if (trigger.Operands[rule.TriggerOperandIndex].ValueKind != CpuOperandValueKind.Integer)
            {
                diagnostics.Add(Schema(string.Concat(
                    "Optimization rule '", rule.Name, "' triggers on operand ",
                    rule.TriggerOperandIndex.ToString(CultureInfo.InvariantCulture),
                    " of '", rule.Trigger.ToString(), "', which is not an integer position.")));
            }
        }

        if (trigger is not null && replacement is not null
            && replacement.Operands.Count != trigger.Operands.Count - 1)
        {
            diagnostics.Add(Schema(string.Concat(
                "Optimization rule '", rule.Name, "' replaces '", rule.Trigger.ToString(),
                "' with '", rule.Replacement.ToString(), "', which takes ",
                replacement.Operands.Count.ToString(CultureInfo.InvariantCulture),
                " operands but the rewrite keeps ",
                (trigger.Operands.Count - 1).ToString(CultureInfo.InvariantCulture), ".")));
        }
    }

    private static void ValidateLoweringRule(MergedPack merged, ConditionLoweringRule rule, List<Diagnostic> diagnostics)
    {
        // Every check below mirrors what lowering needs to fire the rule: a
        // rule failing any of them could never lower soundly, so pack authors
        // hear it at load time instead of shipping a dead or lying rule
        // (kk OHM-0022's fail-fast precedent).
        if ((rule.Trigger.Kind == ConditionLoweringTriggerKind.Comparison || rule.Trigger.Kind == ConditionLoweringTriggerKind.BitTest)
            && rule.Trigger.LeftFixedRegister is not null
            && !MergedPack.RegisterKnown(merged.Registers, rule.Trigger.LeftFixedRegister))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' triggers on unknown register '", rule.Trigger.LeftFixedRegister, "'.")));
        }

        if (rule.Trigger.Kind == ConditionLoweringTriggerKind.Comparison
            && rule.Trigger.RightFixedRegister is not null
            && !MergedPack.RegisterKnown(merged.Registers, rule.Trigger.RightFixedRegister))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' triggers on unknown right register '", rule.Trigger.RightFixedRegister, "'.")));
        }

        if (rule.Trigger.Kind == ConditionLoweringTriggerKind.BareCondition
            && !MergedPack.ConditionKnown(merged.ConditionCodes, rule.Trigger.BareConditionName!))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' triggers on unknown condition '", rule.Trigger.BareConditionName, "'.")));
        }

        if (!MergedPack.ConditionKnown(merged.ConditionCodes, rule.BranchCondition))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' branches on unknown condition '", rule.BranchCondition, "'.")));
        }

        if (rule.TrueBranchCondition is not null
            && !MergedPack.ConditionKnown(merged.ConditionCodes, rule.TrueBranchCondition))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' true-branches on unknown condition '", rule.TrueBranchCondition, "'.")));
        }

        for (var step = 0; step < rule.CheckSteps.Count; step++)
        {
            ValidateLoweringStep(merged, rule, rule.CheckSteps[step], diagnostics);
        }

        ValidateLoweringBranchForm(merged, rule, rule.RelativeBranch, "relative", diagnostics);
        ValidateLoweringBranchForm(merged, rule, rule.AbsoluteBranch, "absolute", diagnostics);

        // A relative form without a range rule could never be reach-checked.
        if (rule.RelativeBranch.HasValue
            && MergedPack.TryFindInstruction(merged.Instructions, rule.RelativeBranch.Value, out var relative)
            && !BranchKindExists(merged.BranchRules, relative!.Mnemonic))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' uses relative branch '", relative.Mnemonic,
                "', which has no range rule.")));
        }

        // A fallback promise the rule cannot keep: E7 names one fallback kind
        // but the rule's absolute form is another mnemonic.
        if (rule.RelativeBranch.HasValue
            && rule.AbsoluteBranch.HasValue
            && MergedPack.TryFindInstruction(merged.Instructions, rule.RelativeBranch.Value, out var relativeForm)
            && MergedPack.TryFindInstruction(merged.Instructions, rule.AbsoluteBranch.Value, out var absoluteForm)
            && TryFindBranchRule(merged.BranchRules, relativeForm!.Mnemonic, out var range)
            && range!.OutOfRange == BranchOutOfRangeAction.Fallback
            && !string.Equals(range.FallbackBranchKind, absoluteForm!.Mnemonic, StringComparison.Ordinal))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' falls back to '", absoluteForm.Mnemonic,
                "', but range rule '", relativeForm.Mnemonic, "' falls back to '", range.FallbackBranchKind, "'.")));
        }
    }

    private static void ValidateLoweringStep(
        MergedPack merged,
        ConditionLoweringRule rule,
        ConditionLoweringStep step,
        List<Diagnostic> diagnostics)
    {
        if (step.IsBranch)
        {
            if (step.BranchConditionOverride is not null
                && !MergedPack.ConditionKnown(merged.ConditionCodes, step.BranchConditionOverride))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Lowering rule '", rule.Name, "' overrides branch with unknown condition '", step.BranchConditionOverride, "'.")));
            }

            return;
        }

        if (!MergedPack.TryFindInstruction(merged.Instructions, step.Target!.Value, out var target))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' emits unknown instruction '", step.Target.Value.ToString(), "'.")));
            return;
        }

        if (target!.Expansion is not null)
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' emits synthetic instruction '", target.Mnemonic,
                "', which has no lowering-time size.")));
        }

        if (step.Arguments.Count != target.Operands.Count)
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' passes ",
                step.Arguments.Count.ToString(CultureInfo.InvariantCulture),
                " arguments to '", step.Target.Value.ToString(), "', which takes ",
                target.Operands.Count.ToString(CultureInfo.InvariantCulture), ".")));
            return;
        }

        for (var index = 0; index < step.Arguments.Count; index++)
        {
            ValidateLoweringArgument(merged, rule, step.Arguments[index], target, index, diagnostics);
        }
    }

    private static void ValidateLoweringArgument(
        MergedPack merged,
        ConditionLoweringRule rule,
        ConditionLoweringArgument argument,
        InstructionDefinition target,
        int position,
        List<Diagnostic> diagnostics)
    {
        if (rule.Trigger.Kind == ConditionLoweringTriggerKind.BareCondition
            && argument.Kind != ConditionLoweringArgumentKind.FixedRegister
            && argument.Kind != ConditionLoweringArgumentKind.FixedImmediate)
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' binds a comparison operand without a comparison trigger.")));
            return;
        }

        var pattern = target.Operands[position];
        switch (argument.Kind)
        {
            case ConditionLoweringArgumentKind.LeftRegister:
            case ConditionLoweringArgumentKind.FixedRegister:
            case ConditionLoweringArgumentKind.RightRegister:
                if (pattern.ValueKind != CpuOperandValueKind.Register)
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Lowering rule '", rule.Name, "' binds a register into '", target.Mnemonic,
                        "' operand ", position.ToString(CultureInfo.InvariantCulture), ", which is not a register position.")));
                    return;
                }

                if (argument.Kind == ConditionLoweringArgumentKind.FixedRegister
                    && !MergedPack.RegisterKnown(merged.Registers, argument.FixedRegister!))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Lowering rule '", rule.Name, "' fixes unknown register '", argument.FixedRegister, "'.")));
                    return;
                }

                var bound = argument.Kind switch
                {
                    ConditionLoweringArgumentKind.FixedRegister => argument.FixedRegister!,
                    ConditionLoweringArgumentKind.RightRegister => rule.Trigger.RightFixedRegister,
                    _ => rule.Trigger.LeftFixedRegister,
                };
                if (pattern.FixedRegister is not null
                    && (bound is null || !AsciiMnemonic.Equals(bound, pattern.FixedRegister)))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Lowering rule '", rule.Name, "' binds an open register into '", target.Mnemonic,
                        "' operand ", position.ToString(CultureInfo.InvariantCulture), ", which fixes '",
                        pattern.FixedRegister, "'.")));
                }

                return;
            case ConditionLoweringArgumentKind.RightImmediate:
            case ConditionLoweringArgumentKind.ImmediateHighByte:
            case ConditionLoweringArgumentKind.ImmediateLowByte:
            case ConditionLoweringArgumentKind.BitNumber:
            case ConditionLoweringArgumentKind.FixedImmediate:
                if (pattern.ValueKind != CpuOperandValueKind.Integer)
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Lowering rule '", rule.Name, "' binds an immediate into '", target.Mnemonic,
                        "' operand ", position.ToString(CultureInfo.InvariantCulture), ", which is not an integer position.")));
                }

                return;
            case ConditionLoweringArgumentKind.LeftMemoryOperand:
                if (pattern.ValueKind != CpuOperandValueKind.Address && pattern.ValueKind != CpuOperandValueKind.None)
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Lowering rule '", rule.Name, "' binds a memory operand into '", target.Mnemonic,
                        "' operand ", position.ToString(CultureInfo.InvariantCulture), ", which is not an address position.")));
                }

                return;
            default:
                diagnostics.Add(Schema(string.Concat(
                    "Lowering rule '", rule.Name, "' carries an unknown argument kind.")));
                return;
        }
    }

    private static void ValidateLoweringBranchForm(
        MergedPack merged,
        ConditionLoweringRule rule,
        InstructionReference? reference,
        string form,
        List<Diagnostic> diagnostics)
    {
        if (reference is null)
        {
            return;
        }

        if (!MergedPack.TryFindInstruction(merged.Instructions, reference.Value, out var target))
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' uses unknown ", form, " branch '", reference.Value.ToString(), "'.")));
            return;
        }

        if (target!.Expansion is not null)
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' uses synthetic ", form, " branch '", target.Mnemonic,
                "', which has no lowering-time size.")));
        }

        // Lowering fills condition slots with the rule's branch condition and
        // the single integer/address slot with the skip target; any other
        // shape is unfillable (an unconditional branch would always skip).
        var conditions = 0;
        var targets = 0;
        var unfillable = false;
        for (var index = 0; index < target.Operands.Count; index++)
        {
            var pattern = target.Operands[index];
            if (pattern.ValueKind == CpuOperandValueKind.Condition
                && pattern.FixedRegister is null
                && (pattern.FixedCondition is null || AsciiMnemonic.Equals(pattern.FixedCondition, rule.BranchCondition)))
            {
                conditions++;
            }
            else if ((pattern.ValueKind == CpuOperandValueKind.Integer || pattern.ValueKind == CpuOperandValueKind.Address)
                && pattern.FixedRegister is null
                && pattern.FixedCondition is null)
            {
                targets++;
            }
            else
            {
                unfillable = true;
            }
        }

        if (conditions == 0 || targets != 1 || unfillable)
        {
            diagnostics.Add(Schema(string.Concat(
                "Lowering rule '", rule.Name, "' uses ", form, " branch '", reference.Value.ToString(),
                "', which has an unfillable operand shape.")));
        }
    }

    private static void ValidateInstruction(MergedPack merged, InstructionDefinition instruction, List<Diagnostic> diagnostics)
    {
        for (var index = 0; index < instruction.Operands.Count; index++)
        {
            var pattern = instruction.Operands[index];
            if (!MergedPack.ModeExists(merged.Modes, pattern.ModeName))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", instruction.Mnemonic, "' uses unknown addressing mode '", pattern.ModeName, "'.")));
            }

            if (pattern.FixedRegister is not null && !MergedPack.RegisterKnown(merged.Registers, pattern.FixedRegister))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", instruction.Mnemonic, "' fixes unknown register '", pattern.FixedRegister, "'.")));
            }

            if (pattern.FixedCondition is not null && !MergedPack.ConditionKnown(merged.ConditionCodes, pattern.FixedCondition))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", instruction.Mnemonic, "' fixes unknown condition '", pattern.FixedCondition, "'.")));
            }
        }

        for (var word = 0; word < instruction.Encoding.Words.Count; word++)
        {
            var encodingWord = instruction.Encoding.Words[word];
            if (encodingWord.WhenState is not null)
            {
                ValidateStateCondition(merged, encodingWord.WhenState, instruction.Mnemonic, diagnostics);
            }

            for (var field = 0; field < encodingWord.Fields.Count; field++)
            {
                var source = encodingWord.Fields[field].Source;
                if (source.Kind == FieldValueSourceKind.Operand && source.OperandIndex >= instruction.Operands.Count)
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Instruction '", instruction.Mnemonic, "' binds field '", encodingWord.Fields[field].Name,
                        "' to missing operand ", source.OperandIndex.ToString(CultureInfo.InvariantCulture), ".")));
                }

                if (source.Kind == FieldValueSourceKind.State
                    && !MergedPack.TryFindStateVariable(merged.StateVariables, source.StateVariable!, out _))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Instruction '", instruction.Mnemonic, "' reads unknown state variable '", source.StateVariable, "'.")));
                }

                if (source.Kind == FieldValueSourceKind.Fixed
                    && !FixedFits(encodingWord.Fields[field]))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Instruction '", instruction.Mnemonic, "' fixes field '", encodingWord.Fields[field].Name,
                        "' to ", source.FixedBits.ToString(CultureInfo.InvariantCulture), " beyond its ",
                        encodingWord.Fields[field].BitWidth.ToString(CultureInfo.InvariantCulture), " bits.")));
                }
            }
        }

        if (instruction.Expansion is not null)
        {
            for (var step = 0; step < instruction.Expansion.Steps.Count; step++)
            {
                ValidateSynthesisStep(merged, instruction, instruction.Expansion.Steps[step], diagnostics);
            }
        }
    }

    private static void ValidateSynthesisStep(
        MergedPack merged,
        InstructionDefinition outer,
        SynthesisStep step,
        List<Diagnostic> diagnostics)
    {
        if (!MergedPack.TryFindInstruction(merged.Instructions, step.Target, out var target))
        {
            diagnostics.Add(Schema(string.Concat(
                "Instruction '", outer.Mnemonic, "' expands through unknown instruction '", step.Target.ToString(), "'.")));
            return;
        }

        if (step.Arguments.Count != target!.Operands.Count)
        {
            diagnostics.Add(Schema(string.Concat(
                "Instruction '", outer.Mnemonic, "' passes ", step.Arguments.Count.ToString(CultureInfo.InvariantCulture),
                " arguments to '", step.Target.ToString(), "', which takes ",
                target.Operands.Count.ToString(CultureInfo.InvariantCulture), ".")));
        }

        for (var index = 0; index < step.Arguments.Count; index++)
        {
            var argument = step.Arguments[index];
            if (argument.Kind == SynthesisArgumentKind.OuterOperand && argument.OuterOperandIndex >= outer.Operands.Count)
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", outer.Mnemonic, "' binds missing outer operand ",
                    argument.OuterOperandIndex.ToString(CultureInfo.InvariantCulture), ".")));
            }

            if (argument.Kind == SynthesisArgumentKind.FixedRegister && !MergedPack.RegisterKnown(merged.Registers, argument.FixedRegister!))
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", outer.Mnemonic, "' fixes unknown register '", argument.FixedRegister, "'.")));
            }

            // Fail fast on negative synthesis values (kk OHM-0021): the
            // encoder refuses them too, but pack authors should hear it at
            // load time, like fixed-field overflow. Silent wrap stays banned.
            if (argument.Kind == SynthesisArgumentKind.FixedValue && argument.FixedValue < 0)
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", outer.Mnemonic, "' fixes a negative value ",
                    argument.FixedValue.ToString(CultureInfo.InvariantCulture), ".")));
            }

            if (argument.Kind == SynthesisArgumentKind.FixedRegister
                && MergedPack.TryFindRegister(merged.Registers, argument.FixedRegister!, out var fixedRegister)
                && fixedRegister!.Code < 0)
            {
                diagnostics.Add(Schema(string.Concat(
                    "Instruction '", outer.Mnemonic, "' fixes register '", fixedRegister.Name,
                    "', which has a negative encoding code.")));
            }
        }
    }

    private static void ValidateStateCondition(
        MergedPack merged,
        StateCondition condition,
        string mnemonic,
        List<Diagnostic> diagnostics)
    {
        if (!MergedPack.TryFindStateVariable(merged.StateVariables, condition.VariableName, out var variable))
        {
            diagnostics.Add(Schema(string.Concat(
                "Instruction '", mnemonic, "' tests unknown state variable '", condition.VariableName, "'.")));
        }
        else if (!MergedPack.ValueKnown(variable!, condition.ExpectedValue))
        {
            diagnostics.Add(Schema(string.Concat(
                "Instruction '", mnemonic, "' tests '", condition.VariableName,
                "' against unknown value '", condition.ExpectedValue, "'.")));
        }
    }

    private static void ValidateIndistinguishablePatterns(MergedPack merged, List<Diagnostic> diagnostics)
    {
        for (var index = 0; index < merged.Instructions.Count; index++)
        {
            var current = merged.Instructions[index];
            if (!TryBuildMatchSignature(merged, current, out var currentSignature))
            {
                continue;
            }

            for (var earlier = 0; earlier < index; earlier++)
            {
                var prior = merged.Instructions[earlier];
                if (!AsciiMnemonic.Equals(prior.Mnemonic, current.Mnemonic)
                    || prior.Operands.Count != current.Operands.Count)
                {
                    continue;
                }

                if (!TryBuildMatchSignature(merged, prior, out var priorSignature))
                {
                    continue;
                }

                if (SignaturesEqual(priorSignature!, currentSignature!))
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Instruction '", current.Mnemonic, "' has indistinguishable duplicate operand patterns (pattern ",
                        OccurrenceInList(merged.Instructions, earlier).ToString(CultureInfo.InvariantCulture),
                        " and pattern ",
                        OccurrenceInList(merged.Instructions, index).ToString(CultureInfo.InvariantCulture),
                        ").")));
                    break;
                }
            }
        }
    }

    private static bool TryBuildMatchSignature(
        MergedPack merged,
        InstructionDefinition instruction,
        out PositionDiscriminator[]? signature)
    {
        var keys = new PositionDiscriminator[instruction.Operands.Count];
        for (var position = 0; position < instruction.Operands.Count; position++)
        {
            var pattern = instruction.Operands[position];
            if (!MergedPack.TryFindMode(merged.Modes, pattern.ModeName, out var mode) || mode is null)
            {
                signature = null;
                return false;
            }

            if (!TryBuildPositionDiscriminator(merged, pattern, mode, out keys[position]))
            {
                signature = null;
                return false;
            }
        }

        signature = keys;
        return true;
    }

    private static bool TryBuildPositionDiscriminator(
        MergedPack merged,
        OperandPattern pattern,
        AddressingModeDefinition mode,
        out PositionDiscriminator discriminator)
    {
        discriminator = default;
        switch (mode.Notation)
        {
            case OperandNotationKind.Register:
                if ((mode.ValueKind != CpuOperandValueKind.Register && mode.ValueKind != CpuOperandValueKind.None)
                    || pattern.FixedCondition is not null)
                {
                    return false;
                }

                discriminator = new PositionDiscriminator(
                    OperandNotationKind.Register,
                    pattern.WidthBits,
                    CanonicalRegisterName(merged, pattern.FixedRegister));
                return true;
            case OperandNotationKind.Condition:
                if ((mode.ValueKind != CpuOperandValueKind.Condition && mode.ValueKind != CpuOperandValueKind.None)
                    || pattern.FixedRegister is not null)
                {
                    return false;
                }

                discriminator = new PositionDiscriminator(
                    OperandNotationKind.Condition,
                    0,
                    CanonicalConditionName(merged, pattern.FixedCondition));
                return true;
            case OperandNotationKind.Immediate:
                if ((mode.ValueKind != CpuOperandValueKind.Integer
                        && mode.ValueKind != CpuOperandValueKind.Address
                        && mode.ValueKind != CpuOperandValueKind.None)
                    || pattern.FixedRegister is not null
                    || pattern.FixedCondition is not null)
                {
                    return false;
                }

                discriminator = new PositionDiscriminator(
                    OperandNotationKind.Immediate,
                    0,
                    pattern.FixedValue.HasValue ? pattern.FixedValue.Value.ToString(CultureInfo.InvariantCulture) : null);
                return true;
            case OperandNotationKind.IndirectRegister:
                if ((mode.ValueKind != CpuOperandValueKind.Address && mode.ValueKind != CpuOperandValueKind.None)
                    || pattern.FixedCondition is not null)
                {
                    return false;
                }

                discriminator = new PositionDiscriminator(
                    OperandNotationKind.IndirectRegister,
                    0,
                    CanonicalRegisterName(merged, pattern.FixedRegister));
                return true;
            case OperandNotationKind.IndirectIndexed:
                if ((mode.ValueKind != CpuOperandValueKind.Address && mode.ValueKind != CpuOperandValueKind.None)
                    || pattern.FixedCondition is not null)
                {
                    return false;
                }

                discriminator = new PositionDiscriminator(
                    OperandNotationKind.IndirectIndexed,
                    0,
                    CanonicalRegisterName(merged, pattern.FixedRegister));
                return true;
            case OperandNotationKind.IndirectAbsolute:
                if ((mode.ValueKind != CpuOperandValueKind.Address && mode.ValueKind != CpuOperandValueKind.None)
                    || pattern.FixedRegister is not null
                    || pattern.FixedCondition is not null)
                {
                    return false;
                }

                discriminator = new PositionDiscriminator(OperandNotationKind.IndirectAbsolute, 0, null);
                return true;
            default:
                return false;
        }
    }

    private static string? CanonicalRegisterName(MergedPack merged, string? name)
    {
        if (name is null)
        {
            return null;
        }

        return MergedPack.TryFindRegister(merged.Registers, name, out var register) && register is not null
            ? register.Name
            : name;
    }

    private static string? CanonicalConditionName(MergedPack merged, string? name)
    {
        if (name is null)
        {
            return null;
        }

        for (var index = 0; index < merged.ConditionCodes.Count; index++)
        {
            if (AsciiMnemonic.Equals(merged.ConditionCodes[index].Name, name))
            {
                return merged.ConditionCodes[index].Name;
            }
        }

        return name;
    }

    private static bool SignaturesEqual(PositionDiscriminator[] left, PositionDiscriminator[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (var index = 0; index < left.Length; index++)
        {
            if (!left[index].Equals(right[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static int OccurrenceInList(List<InstructionDefinition> instructions, int slot)
    {
        var mnemonic = instructions[slot].Mnemonic;
        var occurrence = 0;
        for (var index = 0; index < slot; index++)
        {
            if (AsciiMnemonic.Equals(instructions[index].Mnemonic, mnemonic))
            {
                occurrence++;
            }
        }

        return occurrence;
    }

    private readonly struct PositionDiscriminator : IEquatable<PositionDiscriminator>
    {
        internal PositionDiscriminator(OperandNotationKind notation, int widthBits, string? fixedToken)
        {
            Notation = notation;
            WidthBits = widthBits;
            FixedToken = fixedToken;
        }

        internal OperandNotationKind Notation { get; }

        internal int WidthBits { get; }

        internal string? FixedToken { get; }

        public bool Equals(PositionDiscriminator other) =>
            Notation == other.Notation
            && WidthBits == other.WidthBits
            && (FixedToken is null
                ? other.FixedToken is null
                : other.FixedToken is not null && AsciiMnemonic.Equals(FixedToken, other.FixedToken));
    }

    private static void ValidateSynthesisCycles(MergedPack merged, List<Diagnostic> diagnostics)
    {
        var state = new int[merged.Instructions.Count];
        for (var index = 0; index < merged.Instructions.Count; index++)
        {
            if (state[index] == 0)
            {
                VisitForCycle(merged, index, state, diagnostics);
            }
        }
    }

    private static void VisitForCycle(MergedPack merged, int index, int[] state, List<Diagnostic> diagnostics)
    {
        state[index] = 1;

        var expansion = merged.Instructions[index].Expansion;
        if (expansion is not null)
        {
            for (var step = 0; step < expansion.Steps.Count; step++)
            {
                var target = FindInstructionIndex(merged.Instructions, expansion.Steps[step].Target);
                if (target < 0)
                {
                    continue;
                }

                if (state[target] == 1)
                {
                    diagnostics.Add(Schema(string.Concat(
                        "Instruction '", merged.Instructions[index].Mnemonic,
                        "' expands through itself (synthesis cycle).")));
                }
                else if (state[target] == 0)
                {
                    VisitForCycle(merged, target, state, diagnostics);
                }
            }
        }

        state[index] = 2;
    }

    private static void ValidateKit(CpuPack leaf, List<Diagnostic> diagnostics)
    {
        var kit = leaf.VerificationKit;
        for (var index = 0; index < kit.Cases.Count; index++)
        {
            if (kit.Cases[index] is null || !kit.Cases[index].IsValid)
            {
                diagnostics.Add(Schema(At(
                    leaf,
                    string.Concat("verification case ", index.ToString(CultureInfo.InvariantCulture), " is malformed."))));
            }
        }

        for (var index = 0; index < kit.Cases.Count; index++)
        {
            for (var earlier = 0; earlier < index; earlier++)
            {
                if (kit.Cases[earlier] is not null
                    && kit.Cases[index] is not null
                    && string.Equals(kit.Cases[earlier].CaseId, kit.Cases[index].CaseId, StringComparison.Ordinal))
                {
                    diagnostics.Add(Schema(At(
                        leaf,
                        string.Concat("verification case id '", kit.Cases[index].CaseId, "' repeats."))));
                }
            }
        }
    }

    private static int FindInstructionIndex(List<InstructionDefinition> instructions, InstructionReference reference)
    {
        var occurrence = 0;
        for (var index = 0; index < instructions.Count; index++)
        {
            if (!AsciiMnemonic.Equals(instructions[index].Mnemonic, reference.Mnemonic))
            {
                continue;
            }

            if (occurrence == reference.PatternIndex)
            {
                return index;
            }

            occurrence++;
        }

        return -1;
    }

    private static string SeparatorText(ExtendedNotationSeparator separator) =>
        separator == ExtendedNotationSeparator.Comma ? "," : "=";

    private static bool FixedFits(EncodingField field) =>
        field.BitWidth >= 32 || field.Source.FixedBits < (1u << field.BitWidth);

    private static bool BranchKindExists(List<BranchRangeRule> rules, string kind) =>
        TryFindBranchRule(rules, kind, out _);

    private static bool TryFindBranchRule(List<BranchRangeRule> rules, string kind, out BranchRangeRule? rule)
    {
        for (var index = 0; index < rules.Count; index++)
        {
            if (string.Equals(rules[index].BranchKind, kind, StringComparison.Ordinal))
            {
                rule = rules[index];
                return true;
            }
        }

        rule = null;
        return false;
    }

    private static string At(CpuPack pack, string detail) =>
        string.Concat("Pack '", pack.PackId.Value, "': ", detail);

    private static Diagnostic Schema(string message) => Single(PackDiagnosticCodes.SchemaViolation, message);

    private static Diagnostic Single(string code, string message) =>
        new(Code(code), null, message);

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException(string.Concat("The diagnostic code '", value, "' is malformed."));
        }

        return code;
    }

    private sealed class MergedPack
    {
        internal MergedPack(AddressModel addressModel)
        {
            AddressModel = addressModel;
        }

        internal AddressModel AddressModel { get; }

        internal List<RegisterDefinition> Registers { get; } = new();

        internal List<ConditionCodeDefinition> ConditionCodes { get; } = new();

        internal List<CpuSubsetId> Subsets { get; } = new();

        internal List<AddressingModeDefinition> Modes { get; } = new();

        internal List<InstructionDefinition> Instructions { get; } = new();

        internal List<AssemblerStateVariable> StateVariables { get; } = new();

        internal List<StateTransition> Transitions { get; } = new();

        internal List<NotationOptimizationRule> OptimizationRules { get; } = new();

        internal List<BranchRangeRule> BranchRules { get; } = new();

        internal List<ConditionLoweringRule> LoweringRules { get; } = new();

        internal List<CpuDiagnosticDefinition> Diagnostics { get; } = new();

        internal List<DialectMapping> Mappings { get; } = new();

        internal List<ExtendedNotationRule> ExtendedNotations { get; } = new();

        internal List<string> MultiOperandMnemonics { get; } = new();

        internal List<ChainedThreeOperandRule> ChainedThreeOperandRules { get; } = new();

        private List<CpuSubsetId> AddedInstructionOwners { get; } = new();

        internal void SeedRootInstruction(InstructionDefinition instruction)
        {
            Instructions.Add(instruction);
            AddedInstructionOwners.Add(default);
        }

        internal bool AddRegister(RegisterDefinition register, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < Registers.Count; index++)
            {
                if (Collides(Registers[index], register))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("register '", register.Name, "' repeats."))));
                    return false;
                }
            }

            Registers.Add(register);
            return true;
        }

        internal bool AddSubset(CpuSubsetId subset, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < Subsets.Count; index++)
            {
                if (Subsets[index].Equals(subset))
                {
                    return true;
                }
            }

            Subsets.Add(subset);
            return true;
        }

        internal bool AddMode(AddressingModeDefinition mode, CpuPack pack, List<Diagnostic> diagnostics)
        {
            if (ModeExists(Modes, mode.Name))
            {
                diagnostics.Add(Schema(At(pack, string.Concat("addressing mode '", mode.Name, "' repeats."))));
                return false;
            }

            Modes.Add(mode);
            return true;
        }

        internal bool AddStateVariable(AssemblerStateVariable variable, CpuPack pack, List<Diagnostic> diagnostics)
        {
            if (TryFindStateVariable(StateVariables, variable.Name, out _))
            {
                diagnostics.Add(Schema(At(pack, string.Concat("state variable '", variable.Name, "' repeats."))));
                return false;
            }

            StateVariables.Add(variable);
            return true;
        }

        internal bool AddTransition(StateTransition transition, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < Transitions.Count; index++)
            {
                if (AsciiMnemonic.Equals(Transitions[index].TriggerMnemonic, transition.TriggerMnemonic)
                    && string.Equals(Transitions[index].VariableName, transition.VariableName, StringComparison.Ordinal))
                {
                    diagnostics.Add(Schema(At(
                        pack,
                        string.Concat(
                            "state transition on '", transition.TriggerMnemonic,
                            "' for '", transition.VariableName, "' repeats."))));
                    return false;
                }
            }

            Transitions.Add(transition);
            return true;
        }

        internal bool AddOptimizationRule(NotationOptimizationRule rule, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < OptimizationRules.Count; index++)
            {
                if (string.Equals(OptimizationRules[index].Name, rule.Name, StringComparison.Ordinal))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("optimization rule '", rule.Name, "' repeats."))));
                    return false;
                }
            }

            OptimizationRules.Add(rule);
            return true;
        }

        internal bool AddBranchRule(BranchRangeRule rule, CpuPack pack, List<Diagnostic> diagnostics)
        {
            if (CpuPackLoader.BranchKindExists(BranchRules, rule.BranchKind))
            {
                diagnostics.Add(Schema(At(pack, string.Concat("branch rule '", rule.BranchKind, "' repeats."))));
                return false;
            }

            BranchRules.Add(rule);
            return true;
        }

        internal bool AddLoweringRule(ConditionLoweringRule rule, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < LoweringRules.Count; index++)
            {
                if (string.Equals(LoweringRules[index].Name, rule.Name, StringComparison.Ordinal))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("lowering rule '", rule.Name, "' repeats."))));
                    return false;
                }
            }

            LoweringRules.Add(rule);
            return true;
        }

        internal bool AddDiagnostic(CpuDiagnosticDefinition diagnostic, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < Diagnostics.Count; index++)
            {
                if (string.Equals(Diagnostics[index].Code, diagnostic.Code, StringComparison.Ordinal))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("diagnostic '", diagnostic.Code, "' repeats."))));
                    return false;
                }
            }

            Diagnostics.Add(diagnostic);
            return true;
        }

        internal bool AddMapping(DialectMapping mapping, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < Mappings.Count; index++)
            {
                if (AsciiMnemonic.Equals(Mappings[index].Spelling, mapping.Spelling))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("dialect spelling '", mapping.Spelling, "' repeats."))));
                    return false;
                }
            }

            Mappings.Add(mapping);
            return true;
        }

        internal bool AddExtendedNotation(ExtendedNotationRule rule, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < ExtendedNotations.Count; index++)
            {
                var earlier = ExtendedNotations[index];
                if (earlier.Separator == rule.Separator
                    && AsciiMnemonic.Equals(earlier.TargetMnemonic, rule.TargetMnemonic))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat(
                        "extended notation '",
                        CpuPackLoader.SeparatorText(rule.Separator),
                        "' targeting '",
                        rule.TargetMnemonic,
                        "' repeats."))));
                    return false;
                }
            }

            ExtendedNotations.Add(rule);
            return true;
        }

        internal bool AddMultiOperandMnemonic(string mnemonic, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < MultiOperandMnemonics.Count; index++)
            {
                if (AsciiMnemonic.Equals(MultiOperandMnemonics[index], mnemonic))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("multi-operand mnemonic '", mnemonic, "' repeats."))));
                    return false;
                }
            }

            MultiOperandMnemonics.Add(mnemonic);
            return true;
        }

        internal bool AddChainedThreeOperandRule(ChainedThreeOperandRule rule, CpuPack pack, List<Diagnostic> diagnostics)
        {
            for (var index = 0; index < ChainedThreeOperandRules.Count; index++)
            {
                if (AsciiMnemonic.Equals(ChainedThreeOperandRules[index].TargetMnemonic, rule.TargetMnemonic))
                {
                    diagnostics.Add(Schema(At(pack, string.Concat("chained three-operand rule for '", rule.TargetMnemonic, "' repeats."))));
                    return false;
                }
            }

            ChainedThreeOperandRules.Add(rule);
            return true;
        }

        internal bool ApplyDelta(DeltaItem item, CpuPack pack, List<Diagnostic> diagnostics)
        {
            switch (item.Kind)
            {
                case DeltaKind.AddInstruction:
                    Instructions.Add(item.Instruction!);
                    AddedInstructionOwners.Add(pack.OwnSubset);
                    return true;
                case DeltaKind.RemoveInstruction:
                    {
                        var slot = CpuPackLoader.FindInstructionIndex(Instructions, item.Target!.Value);
                        if (slot < 0)
                        {
                            diagnostics.Add(Schema(At(
                                pack,
                                string.Concat("delta removes unknown instruction '", item.Target.Value.ToString(), "'."))));
                            return false;
                        }

                        RemoveInstructionAt(slot);
                        return true;
                    }

                case DeltaKind.OverrideInstruction:
                    {
                        var slot = CpuPackLoader.FindInstructionIndex(Instructions, item.Target!.Value);
                        if (slot < 0)
                        {
                            diagnostics.Add(Schema(At(
                                pack,
                                string.Concat("delta overrides unknown instruction '", item.Target.Value.ToString(), "'."))));
                            return false;
                        }

                        SetInstructionAt(slot, item.Instruction!);
                        return true;
                    }

                case DeltaKind.AddRegister:
                    return AddRegister(item.Register!, pack, diagnostics);
                case DeltaKind.AddMode:
                    return AddMode(item.Mode!, pack, diagnostics);
                case DeltaKind.AddStateVariable:
                    return AddStateVariable(item.StateVariable!, pack, diagnostics);
                case DeltaKind.AddTransition:
                    return AddTransition(item.Transition!, pack, diagnostics);
                case DeltaKind.AddOptimizationRule:
                    return AddOptimizationRule(item.OptimizationRule!, pack, diagnostics);
                case DeltaKind.AddBranchRule:
                    return AddBranchRule(item.BranchRule!, pack, diagnostics);
                case DeltaKind.AddLoweringRule:
                    return AddLoweringRule(item.LoweringRule!, pack, diagnostics);
                case DeltaKind.AddDiagnostic:
                    return AddDiagnostic(item.Diagnostic!, pack, diagnostics);
                case DeltaKind.AddDialectMapping:
                    return AddMapping(item.DialectMapping!, pack, diagnostics);
                case DeltaKind.AddSubset:
                    return AddSubset(item.Subset!.Value, pack, diagnostics);
                default:
                    diagnostics.Add(Schema(At(pack, "delta item has an unknown kind.")));
                    return false;
            }
        }

        internal bool AssignSubsetDefaults(List<Diagnostic> diagnostics)
        {
            var clean = true;

            for (var index = 0; index < Instructions.Count; index++)
            {
                var instruction = Instructions[index];
                if (instruction.Subsets.Count == 0 && OwnerOf(index, out var owner))
                {
                    Instructions[index] = WithSubsets(instruction, new[] { owner });
                    instruction = Instructions[index];
                }

                for (var subset = 0; subset < instruction.Subsets.Count; subset++)
                {
                    if (!SubsetDeclared(Subsets, instruction.Subsets[subset]))
                    {
                        diagnostics.Add(Schema(string.Concat(
                            "Instruction '", instruction.Mnemonic, "' belongs to undeclared subset '",
                            instruction.Subsets[subset].Value, "'.")));
                        clean = false;
                    }
                }
            }

            return clean;
        }

        internal static bool MnemonicExists(List<InstructionDefinition> instructions, string mnemonic)
        {
            for (var index = 0; index < instructions.Count; index++)
            {
                if (AsciiMnemonic.Equals(instructions[index].Mnemonic, mnemonic))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool ModeExists(List<AddressingModeDefinition> modes, string name) =>
            TryFindMode(modes, name, out _);

        internal static bool TryFindMode(
            List<AddressingModeDefinition> modes,
            string name,
            out AddressingModeDefinition? mode)
        {
            for (var index = 0; index < modes.Count; index++)
            {
                if (string.Equals(modes[index].Name, name, StringComparison.Ordinal))
                {
                    mode = modes[index];
                    return true;
                }
            }

            mode = null;
            return false;
        }

        internal static bool RegisterKnown(List<RegisterDefinition> registers, string name) =>
            TryFindRegister(registers, name, out _);

        internal static bool ConditionKnown(List<ConditionCodeDefinition> conditions, string name)
        {
            for (var index = 0; index < conditions.Count; index++)
            {
                if (AsciiMnemonic.Equals(conditions[index].Name, name))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool TryFindRegister(
            List<RegisterDefinition> registers,
            string name,
            out RegisterDefinition? register)
        {
            for (var index = 0; index < registers.Count; index++)
            {
                var candidate = registers[index];
                if (AsciiMnemonic.Equals(candidate.Name, name))
                {
                    register = candidate;
                    return true;
                }

                for (var alias = 0; alias < candidate.Aliases.Count; alias++)
                {
                    if (AsciiMnemonic.Equals(candidate.Aliases[alias], name))
                    {
                        register = candidate;
                        return true;
                    }
                }
            }

            register = null;
            return false;
        }

        internal static bool TryFindStateVariable(
            List<AssemblerStateVariable> variables,
            string name,
            out AssemblerStateVariable? variable)
        {
            for (var index = 0; index < variables.Count; index++)
            {
                if (string.Equals(variables[index].Name, name, StringComparison.Ordinal))
                {
                    variable = variables[index];
                    return true;
                }
            }

            variable = null;
            return false;
        }

        internal static bool ValueKnown(AssemblerStateVariable variable, string value)
        {
            for (var index = 0; index < variable.PossibleValues.Count; index++)
            {
                if (string.Equals(variable.PossibleValues[index], value, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool TryFindInstruction(
            List<InstructionDefinition> instructions,
            InstructionReference reference,
            out InstructionDefinition? definition)
        {
            var slot = CpuPackLoader.FindInstructionIndex(instructions, reference);
            if (slot < 0)
            {
                definition = null;
                return false;
            }

            definition = instructions[slot];
            return true;
        }

        private static bool Collides(RegisterDefinition left, RegisterDefinition right)
        {
            if (AsciiMnemonic.Equals(left.Name, right.Name))
            {
                return true;
            }

            for (var index = 0; index < left.Aliases.Count; index++)
            {
                if (AsciiMnemonic.Equals(left.Aliases[index], right.Name))
                {
                    return true;
                }
            }

            for (var index = 0; index < right.Aliases.Count; index++)
            {
                if (AsciiMnemonic.Equals(right.Aliases[index], left.Name))
                {
                    return true;
                }

                for (var earlier = 0; earlier < left.Aliases.Count; earlier++)
                {
                    if (AsciiMnemonic.Equals(left.Aliases[earlier], right.Aliases[index]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool SubsetDeclared(List<CpuSubsetId> subsets, CpuSubsetId subset)
        {
            for (var index = 0; index < subsets.Count; index++)
            {
                if (subsets[index].Equals(subset))
                {
                    return true;
                }
            }

            return false;
        }

        private static InstructionDefinition WithSubsets(InstructionDefinition instruction, CpuSubsetId[] subsets) =>
            new(
                instruction.Mnemonic,
                instruction.Operands,
                instruction.Encoding,
                instruction.Expansion,
                subsets,
                instruction.Status,
                instruction.ApplicableRevisions,
                instruction.Confidence,
                instruction.EncoderPluginId);

        private void RemoveInstructionAt(int slot)
        {
            Instructions.RemoveAt(slot);
            AddedInstructionOwners.RemoveAt(slot);
        }

        private void SetInstructionAt(int slot, InstructionDefinition instruction)
        {
            Instructions[slot] = instruction;
            AddedInstructionOwners[slot] = default;
        }

        private bool OwnerOf(int slot, out CpuSubsetId owner)
        {
            if (slot < AddedInstructionOwners.Count && AddedInstructionOwners[slot].IsValid)
            {
                owner = AddedInstructionOwners[slot];
                return true;
            }

            owner = default;
            return false;
        }
    }
}
