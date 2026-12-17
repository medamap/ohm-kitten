using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// The generic pack-driven condition lowering: the first
/// <see cref="IPackConditionLowering"/> implementation. Matches one generic
/// condition against the pack's descent table in pack order (first match
/// wins), emits the check steps with bound operands, then selects the skip
/// branch by policy and E7 reach: relative when required and reaching,
/// absolute when forced or fallen back to, automatic by the range rules.
/// Fails closed with no steps and one diagnostic. Stateless and thread-safe;
/// diagnostics carry no source location because the result pairs them with
/// the source statement's provenance chain instead.
/// </summary>
internal sealed class PackConditionLowering : IPackConditionLowering
{
    private const string OutOfRangeCode = "OHM-GEN-003";
    private const string OutOfRangeMessage = "Out of renge";
    private const string RelativeErrorCode = "OHM-GEN-004";
    private const string RelativeErrorMessage = "Relative eror";

    public PackLoweringResult Lower(
        CpuConditionNode condition,
        CpuBranchPolicy policy,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        PackLoweringSite site)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(site);

        if (!site.IsValid)
        {
            throw new ArgumentException("Lowering requires a valid site.", nameof(site));
        }

        if (policy is not (CpuBranchPolicy.Relative or CpuBranchPolicy.Absolute or CpuBranchPolicy.Automatic))
        {
            throw new ArgumentOutOfRangeException(nameof(policy), "Lowering requires a known branch policy.");
        }

        if (!condition.IsValid)
        {
            return Fail(site, PackProblem("The condition is malformed."));
        }

        if (!TryMatchRule(pack, condition, out var match, out var overflow)
            || match is null)
        {
            return overflow.HasValue
                ? Fail(site, OutOfRange(overflow.Value.Value, overflow.Value.WidthBits))
                : Fail(site, NoRule(condition));
        }

        if (!match.Rule.IsValid)
        {
            return Fail(site, PackProblem(string.Concat(
                "Lowering rule '", match.Rule.Name, "' is malformed.")));
        }

        return Emit(match, policy, pack, state, site);
    }

    private static bool TryMatchRule(
        ResolvedCpuPack pack,
        CpuConditionNode condition,
        out RuleMatch? match,
        out OverflowShape? overflow)
    {
        match = null;
        overflow = null;

        for (var index = 0; index < pack.LoweringRules.Count; index++)
        {
            var rule = pack.LoweringRules[index];
            if (rule is null)
            {
                continue;
            }

            if (condition.IsOperator)
            {
                if (rule.Trigger.Kind == ConditionLoweringTriggerKind.BitTest)
                {
                    if (TryMatchBitTest(pack, rule, condition, out var bitCandidate, out var bitShape))
                    {
                        match = bitCandidate;
                        return true;
                    }

                    if (bitShape.HasValue && !overflow.HasValue)
                    {
                        overflow = bitShape;
                    }
                }
                else if (TryMatchComparison(pack, rule, condition, out var candidate, out var shape))
                {
                    match = candidate;
                    return true;
                }
                else if (shape.HasValue && !overflow.HasValue)
                {
                    overflow = shape;
                }
            }
            else if (TryMatchBare(rule, condition))
            {
                match = new RuleMatch(rule, null, null, null, 0, 0, null);
                return true;
            }
        }

        return false;
    }

    private static bool TryMatchComparison(
        ResolvedCpuPack pack,
        ConditionLoweringRule rule,
        CpuConditionNode condition,
        out RuleMatch? match,
        out OverflowShape? shape)
    {
        match = null;
        shape = null;

        var trigger = rule.Trigger;
        if (trigger is null
            || trigger.Kind != ConditionLoweringTriggerKind.Comparison
            || trigger.Operator != condition.Operator
            || condition.Operands.Count != 2)
        {
            return false;
        }

        var left = condition.Operands[0];
        var right = condition.Operands[1];
        if (left is null || right is null
            || left.IsOperator || right.IsOperator
            || left.Term is null || right.Term is null)
        {
            return false;
        }

        if (!TryMatchLeftOperand(pack, trigger, left.Term, out var leftRegister, out var leftMemoryOperand))
        {
            return false;
        }

        switch (trigger.RightKind)
        {
            case ConditionLoweringRightKind.Immediate:
                if (right.Term.Kind != CpuConditionTermKind.Number)
                {
                    return false;
                }

                if (trigger.ForbiddenRightValue.HasValue && right.Term.Number == trigger.ForbiddenRightValue.Value)
                {
                    shape = new OverflowShape(right.Term.Number, trigger.RightWidthBits);
                    return false;
                }

                if (!FitsWidth(right.Term.Number, trigger.RightWidthBits))
                {
                    shape = new OverflowShape(right.Term.Number, trigger.RightWidthBits);
                    return false;
                }

                var adjusted = (long)right.Term.Number + trigger.RightImmediateDelta;
                if (adjusted < 0 || !FitsWidth((uint)adjusted, trigger.RightWidthBits))
                {
                    shape = new OverflowShape(right.Term.Number, trigger.RightWidthBits);
                    return false;
                }

                var literal = trigger.RightImmediateDelta == 0 ? right.Term.Literal : null;
                match = new RuleMatch(rule, leftRegister, leftMemoryOperand, null, (uint)adjusted, 0, literal);
                return true;

            case ConditionLoweringRightKind.ZeroLiteral:
                if (right.Term.Kind != CpuConditionTermKind.Number
                    || right.Term.Number != 0
                    || !IsPlainDecimalZero(right.Term.Literal))
                {
                    return false;
                }

                match = new RuleMatch(rule, leftRegister, leftMemoryOperand, null, 0, 0, right.Term.Literal);
                return true;

            case ConditionLoweringRightKind.Register:
                if (right.Term.Kind != CpuConditionTermKind.Name)
                {
                    return false;
                }

                if (!pack.TryFindRegister(right.Term.Name!, out var rightRegister)
                    || rightRegister is null
                    || rightRegister.WidthBits != trigger.RightWidthBits
                    || (trigger.RightFixedRegister is not null
                        && !AsciiMnemonic.Equals(trigger.RightFixedRegister, rightRegister.Name))
                    || (trigger.RightExcludedRegister is not null
                        && AsciiMnemonic.Equals(trigger.RightExcludedRegister, rightRegister.Name)))
                {
                    return false;
                }

                match = new RuleMatch(rule, leftRegister, leftMemoryOperand, rightRegister, 0, 0, null);
                return true;

            default:
                return false;
        }
    }

    private static bool TryMatchBitTest(
        ResolvedCpuPack pack,
        ConditionLoweringRule rule,
        CpuConditionNode condition,
        out RuleMatch? match,
        out OverflowShape? shape)
    {
        match = null;
        shape = null;

        var trigger = rule.Trigger;
        if (trigger is null
            || trigger.Kind != ConditionLoweringTriggerKind.BitTest
            || trigger.Operator != condition.Operator
            || condition.Operands.Count != 2)
        {
            return false;
        }

        var left = condition.Operands[0];
        var right = condition.Operands[1];
        if (left is null || right is null
            || left.IsOperator || right.IsOperator
            || left.Term is null || right.Term is null
            || left.Term.Kind != CpuConditionTermKind.BitTest
            || right.Term.Kind != CpuConditionTermKind.Number
            || !trigger.BitCompareValue.HasValue
            || right.Term.Number != trigger.BitCompareValue.Value)
        {
            return false;
        }

        if (left.Term.Number > 7)
        {
            shape = new OverflowShape(left.Term.Number, 3);
            return false;
        }

        RegisterDefinition? leftRegister = null;
        CpuOperand? leftMemoryOperand = null;
        if (trigger.LeftMemoryForm is not null)
        {
            if (left.Term.MemoryForm is null
                || !AsciiMnemonic.Equals(trigger.LeftMemoryForm, left.Term.MemoryForm)
                || left.Term.MemoryOperand is null)
            {
                return false;
            }

            leftMemoryOperand = left.Term.MemoryOperand;
        }
        else
        {
            if (left.Term.Name is null
                || !pack.TryFindRegister(left.Term.Name, out leftRegister)
                || leftRegister is null
                || leftRegister.WidthBits != trigger.LeftWidthBits
                || (trigger.LeftFixedRegister is not null
                    && !AsciiMnemonic.Equals(trigger.LeftFixedRegister, leftRegister.Name))
                || IsExcludedLeftRegister(trigger, leftRegister.Name))
            {
                return false;
            }
        }

        match = new RuleMatch(rule, leftRegister, leftMemoryOperand, null, right.Term.Number, left.Term.Number, null);
        return true;
    }

    private static bool TryMatchLeftOperand(
        ResolvedCpuPack pack,
        ConditionLoweringTrigger trigger,
        CpuConditionTerm leftTerm,
        out RegisterDefinition? leftRegister,
        out CpuOperand? leftMemoryOperand)
    {
        leftRegister = null;
        leftMemoryOperand = null;

        ConditionLoweringLeftModifier actualModifier;
        string? registerName;
        string? memoryForm;
        CpuOperand? memoryOperand;

        switch (leftTerm.Kind)
        {
            case CpuConditionTermKind.Name:
                actualModifier = ConditionLoweringLeftModifier.None;
                registerName = leftTerm.Name;
                memoryForm = null;
                memoryOperand = null;
                break;
            case CpuConditionTermKind.MemoryReference:
                actualModifier = ConditionLoweringLeftModifier.None;
                registerName = null;
                memoryForm = leftTerm.MemoryForm;
                memoryOperand = leftTerm.MemoryOperand;
                break;
            case CpuConditionTermKind.PreDecrement:
                actualModifier = ConditionLoweringLeftModifier.PreDecrement;
                registerName = leftTerm.Name;
                memoryForm = leftTerm.MemoryForm;
                memoryOperand = leftTerm.MemoryOperand;
                break;
            case CpuConditionTermKind.PreIncrement:
                actualModifier = ConditionLoweringLeftModifier.PreIncrement;
                registerName = leftTerm.Name;
                memoryForm = leftTerm.MemoryForm;
                memoryOperand = leftTerm.MemoryOperand;
                break;
            default:
                return false;
        }

        if (actualModifier != trigger.LeftModifier)
        {
            return false;
        }

        if (trigger.LeftMemoryForm is not null)
        {
            if (memoryForm is null
                || memoryOperand is null
                || !AsciiMnemonic.Equals(trigger.LeftMemoryForm, memoryForm))
            {
                return false;
            }

            leftMemoryOperand = memoryOperand;
            return true;
        }

        if (registerName is null
            || !pack.TryFindRegister(registerName, out leftRegister)
            || leftRegister is null
            || leftRegister.WidthBits != trigger.LeftWidthBits
            || (trigger.LeftFixedRegister is not null
                && !AsciiMnemonic.Equals(trigger.LeftFixedRegister, leftRegister.Name))
            || IsExcludedLeftRegister(trigger, leftRegister.Name))
        {
            return false;
        }

        return true;
    }

    private static bool IsExcludedLeftRegister(ConditionLoweringTrigger trigger, string registerName)
    {
        for (var i = 0; i < trigger.ExcludedLeftRegisters.Count; i++)
        {
            if (AsciiMnemonic.Equals(trigger.ExcludedLeftRegisters[i], registerName))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPlainDecimalZero(CpuOperandLiteral? literal) =>
        literal is not null
            && literal.IsSourceLiteral
            && literal.Value == 0
            && literal.Radix == 10
            && literal.Digits == 1
            && !literal.HasPrefix
            && !literal.HasSuffix
            && string.Equals(literal.OriginalText, "0", StringComparison.Ordinal);

    private static bool TryMatchBare(ConditionLoweringRule rule, CpuConditionNode condition)
    {
        var trigger = rule.Trigger;
        return trigger is not null
            && trigger.Kind == ConditionLoweringTriggerKind.BareCondition
            && condition.Term is not null
            && condition.Term.Kind == CpuConditionTermKind.Name
            && AsciiMnemonic.Equals(trigger.BareConditionName!, condition.Term.Name!);
    }

    private static bool FitsWidth(uint value, int widthBits) =>
        widthBits switch
        {
            8 => value <= 0xFF,
            16 => value <= 0xFFFF,
            _ => false,
        };

    private static PackLoweringResult Emit(
        RuleMatch match,
        CpuBranchPolicy policy,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        PackLoweringSite site)
    {
        var rule = match.Rule;
        var positions = CountPositions(rule);
        if (site.BranchLabels.Count != positions)
        {
            throw new ArgumentException("The site must carry one branch label per branch position.", nameof(site));
        }

        if (!TryResolveSteps(rule, pack, state, out var sizes, out var problem))
        {
            return Fail(site, problem!.Value);
        }

        var relativeBranch = site.BranchOnTrue && rule.TrueRelativeBranch.HasValue ? rule.TrueRelativeBranch : rule.RelativeBranch;
        var absoluteBranch = site.BranchOnTrue && rule.TrueAbsoluteBranch.HasValue ? rule.TrueAbsoluteBranch : rule.AbsoluteBranch;

        if (!TrySelectBranch(rule, relativeBranch, absoluteBranch, policy, pack, state, site, sizes!, out var selected, out var selectedIsAbsolute, out problem))
        {
            return Fail(site, problem!.Value);
        }

        var steps = new List<CpuInstructionNode>();
        var position = 0;
        for (var index = 0; index < rule.CheckSteps.Count; index++)
        {
            var template = rule.CheckSteps[index];
            if (template.IsBranch)
            {
                string symbol;
                if (template.ChainToFallThrough)
                {
                    if (string.IsNullOrWhiteSpace(site.FallThroughSymbol))
                    {
                        return Fail(site, PackProblem(string.Concat(
                            "Lowering rule '", rule.Name, "' chains to fall-through but site provides no fall-through symbol.")));
                    }

                    symbol = site.FallThroughSymbol;
                }
                else if (template.ChainToNext && position < positions - 1)
                {
                    symbol = site.BranchLabels[position + 1];
                }
                else
                {
                    symbol = site.TargetSymbol;
                }

                if (!TrySelectStepBranchCondition(rule, template, site.BranchOnTrue, out var branchCondition, out problem))
                {
                    return Fail(site, problem!.Value);
                }

                var stepBranchRef = selectedIsAbsolute
                    ? (template.StepAbsoluteBranch ?? selected!.Value)
                    : (template.StepRelativeBranch ?? selected!.Value);

                if (!TryBuildBranch(rule, stepBranchRef, branchCondition!, symbol, pack, out var branch, out problem))
                {
                    return Fail(site, problem!.Value);
                }

                steps.Add(branch!);
                position++;
            }
            else if (!TryBuildCheck(rule, template, match, pack, out var check, out problem))
            {
                return Fail(site, problem!.Value);
            }
            else
            {
                steps.Add(check!);
            }
        }

        // Rules without a branch position (such as bare conditions) close
        // with the selected skip branch.
        if (!HasBranchPosition(rule))
        {
            if (!TrySelectStepBranchCondition(rule, null, site.BranchOnTrue, out var branchCondition, out problem))
            {
                return Fail(site, problem!.Value);
            }

            if (!TryBuildBranch(rule, selected!.Value, branchCondition!, site.TargetSymbol, pack, out var branch, out problem))
            {
                return Fail(site, problem!.Value);
            }

            steps.Add(branch!);
        }

        return new PackLoweringResult(steps, site.Provenance, Array.Empty<Diagnostic>());
    }

    private static bool TrySelectStepBranchCondition(
        ConditionLoweringRule rule,
        ConditionLoweringStep? template,
        bool branchOnTrue,
        out string? condition,
        out Diagnostic? problem)
    {
        problem = null;
        if (template?.BranchConditionOverride is not null)
        {
            if (branchOnTrue)
            {
                condition = null;
                problem = PackProblem(string.Concat(
                    "Lowering rule '", rule.Name, "' uses a step branch condition override and cannot invert for BranchOnTrue."));
                return false;
            }

            condition = template.BranchConditionOverride;
            return true;
        }

        if (branchOnTrue)
        {
            if (string.IsNullOrWhiteSpace(rule.TrueBranchCondition))
            {
                condition = null;
                problem = PackProblem(string.Concat(
                    "Lowering rule '", rule.Name, "' has no TrueBranchCondition for branch-on-true lowering."));
                return false;
            }

            condition = rule.TrueBranchCondition;
            return true;
        }

        condition = rule.BranchCondition;
        return true;
    }

    private static bool HasBranchPosition(ConditionLoweringRule rule)
    {
        for (var index = 0; index < rule.CheckSteps.Count; index++)
        {
            if (rule.CheckSteps[index].IsBranch)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountPositions(ConditionLoweringRule rule)
    {
        var count = 0;
        for (var index = 0; index < rule.CheckSteps.Count; index++)
        {
            if (rule.CheckSteps[index].IsBranch)
            {
                count++;
            }
        }

        return count == 0 ? 1 : count;
    }

    private static bool TryResolveSteps(
        ConditionLoweringRule rule,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        out int[]? sizes,
        out Diagnostic? problem)
    {
        sizes = new int[rule.CheckSteps.Count];
        problem = null;

        for (var index = 0; index < rule.CheckSteps.Count; index++)
        {
            var template = rule.CheckSteps[index];
            if (template.IsBranch)
            {
                sizes[index] = -1;
                continue;
            }

            if (!pack.TryFindInstruction(template.Target!.Value, out var definition) || definition is null)
            {
                problem = PackProblem(string.Concat(
                    "Instruction '", template.Target.Value.ToString(), "' is not defined by pack '", pack.PackId.Value, "'."));
                sizes = null;
                return false;
            }

            if (definition.Expansion is not null)
            {
                problem = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' is synthetic and has no lowering-time size."));
                sizes = null;
                return false;
            }

            if (template.Arguments.Count != definition.Operands.Count)
            {
                problem = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' takes ",
                    definition.Operands.Count.ToString(CultureInfo.InvariantCulture),
                    " operands but ",
                    template.Arguments.Count.ToString(CultureInfo.InvariantCulture),
                    " were bound."));
                sizes = null;
                return false;
            }

            sizes[index] = definition.Encoding.GetSizeBytes(state);
        }

        return true;
    }

    private static bool TrySelectBranch(
        ConditionLoweringRule rule,
        InstructionReference? relativeBranch,
        InstructionReference? absoluteBranch,
        CpuBranchPolicy policy,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        PackLoweringSite site,
        int[] sizes,
        out InstructionReference? selected,
        out bool selectedIsAbsolute,
        out Diagnostic? problem)
    {
        selected = null;
        selectedIsAbsolute = false;
        problem = null;

        if (policy == CpuBranchPolicy.Absolute || relativeBranch is null)
        {
            // Absolute by policy, or structural fallback for conditions
            // without a relative form (the PE/PO/M/P shape): no reach check,
            // the encoder's field widths stay the backstop.
            if (absoluteBranch is null)
            {
                problem = PackProblem(string.Concat(
                    "Lowering rule '", rule.Name, "' has no absolute branch form."));
                return false;
            }

            selected = absoluteBranch;
            selectedIsAbsolute = true;
            return true;
        }

        if (!pack.TryFindInstruction(relativeBranch.Value, out var relative) || relative is null)
        {
            problem = PackProblem(string.Concat(
                "Instruction '", relativeBranch.Value.ToString(), "' is not defined by pack '", pack.PackId.Value, "'."));
            return false;
        }

        if (relative.Expansion is not null)
        {
            problem = PackProblem(string.Concat(
                "Instruction '", relative.Mnemonic, "' is synthetic and has no lowering-time size."));
            return false;
        }

        if (!TryFindRangeRule(pack, relative.Mnemonic, out var range) || range is null)
        {
            problem = PackProblem(string.Concat(
                "Branch '", relative.Mnemonic, "' has no range rule."));
            return false;
        }

        var relativeSize = relative.Encoding.GetSizeBytes(state);
        if (AllBranchesReach(rule, sizes, relativeSize, site, range))
        {
            selected = relativeBranch;
            selectedIsAbsolute = false;
            return true;
        }

        if (policy == CpuBranchPolicy.Relative || range.OutOfRange == BranchOutOfRangeAction.Error)
        {
            problem = RelativeError(rule, relative.Mnemonic, relativeSize, site, sizes, range);
            return false;
        }

        if (absoluteBranch is null)
        {
            problem = PackProblem(string.Concat(
                "Lowering rule '", rule.Name, "' has no absolute branch form."));
            return false;
        }

        selected = absoluteBranch;
        selectedIsAbsolute = true;
        return true;
    }

    private static bool AllBranchesReach(
        ConditionLoweringRule rule,
        int[] sizes,
        int relativeSize,
        PackLoweringSite site,
        BranchRangeRule range)
    {
        // One uniform form across every branch position: relative only when
        // each position reaches its own target (skip or chained next), so no
        // position invalidates the shared choice.
        var layout = LayoutPositions(rule, sizes, relativeSize, site);
        for (var position = 0; position < layout.Sites.Length; position++)
        {
            var target = layout.FallThrough[position]
                ? layout.SequenceEndAddress
                : layout.Chained[position] ? layout.Sites[position + 1] : site.TargetAddress;
            if (!range.Reaches(target - (layout.Sites[position] + relativeSize)))
            {
                return false;
            }
        }

        return true;
    }

    private static BranchLayout LayoutPositions(
        ConditionLoweringRule rule,
        int[] sizes,
        int branchSize,
        PackLoweringSite site)
    {
        var positions = CountPositions(rule);
        var sites = new int[positions];
        var chained = new bool[positions];
        var fallThrough = new bool[positions];
        var offset = 0;
        var position = 0;
        for (var index = 0; index < rule.CheckSteps.Count; index++)
        {
            if (rule.CheckSteps[index].IsBranch)
            {
                sites[position] = site.SequenceBaseAddress + offset;
                chained[position] = rule.CheckSteps[index].ChainToNext && position < positions - 1;
                fallThrough[position] = rule.CheckSteps[index].ChainToFallThrough;
                position++;
                offset += branchSize;
            }
            else
            {
                offset += sizes[index];
            }
        }

        if (position < positions)
        {
            sites[position] = site.SequenceBaseAddress + offset;
            chained[position] = false;
            fallThrough[position] = false;
            offset += branchSize;
        }

        return new BranchLayout(sites, chained, fallThrough, site.SequenceBaseAddress + offset);
    }

    private static bool TryBuildCheck(
        ConditionLoweringRule rule,
        ConditionLoweringStep template,
        RuleMatch match,
        ResolvedCpuPack pack,
        out CpuInstructionNode? node,
        out Diagnostic? problem)
    {
        node = null;
        problem = null;

        if (!pack.TryFindInstruction(template.Target!.Value, out var definition) || definition is null)
        {
            problem = PackProblem(string.Concat(
                "Instruction '", template.Target.Value.ToString(), "' is not defined by pack '", pack.PackId.Value, "'."));
            return false;
        }

        var operands = new CpuOperand[template.Arguments.Count];
        for (var index = 0; index < template.Arguments.Count; index++)
        {
            if (!TryBindArgument(rule, template.Arguments[index], match, pack, out operands[index], out problem))
            {
                node = null;
                return false;
            }
        }

        node = new CpuInstructionNode(template.Target.Value, operands, RenderSourceText(definition.Mnemonic, operands));
        return true;
    }

    private static bool TryBindArgument(
        ConditionLoweringRule rule,
        ConditionLoweringArgument argument,
        RuleMatch match,
        ResolvedCpuPack pack,
        out CpuOperand operand,
        out Diagnostic? problem)
    {
        operand = CpuOperand.Symbol("unbound");
        problem = null;

        switch (argument.Kind)
        {
            case ConditionLoweringArgumentKind.LeftRegister:
                if (match.Left is null)
                {
                    problem = PackProblem(string.Concat(
                        "Lowering rule '", rule.Name, "' binds a comparison operand without a comparison."));
                    return false;
                }

                operand = CpuOperand.Register(match.Left.Name);
                return true;
            case ConditionLoweringArgumentKind.RightImmediate:
                operand = CpuOperand.LiteralOf(match.Literal ?? RenderDecimal(match.Right));
                return true;
            case ConditionLoweringArgumentKind.ImmediateHighByte:
                operand = CpuOperand.LiteralOf(RenderDecimal((match.Right >> 8) & 0xFF));
                return true;
            case ConditionLoweringArgumentKind.ImmediateLowByte:
                operand = CpuOperand.LiteralOf(RenderDecimal(match.Right & 0xFF));
                return true;
            case ConditionLoweringArgumentKind.FixedRegister:
                if (!pack.TryFindRegister(argument.FixedRegister!, out var register) || register is null)
                {
                    problem = PackProblem(string.Concat(
                        "Lowering rule '", rule.Name, "' fixes unknown register '", argument.FixedRegister, "'."));
                    return false;
                }

                operand = CpuOperand.Register(register.Name);
                return true;
            case ConditionLoweringArgumentKind.RightRegister:
                if (match.RightRegister is null)
                {
                    problem = PackProblem(string.Concat(
                        "Lowering rule '", rule.Name, "' binds a right register without a register comparison."));
                    return false;
                }

                operand = CpuOperand.Register(match.RightRegister.Name);
                return true;
            case ConditionLoweringArgumentKind.BitNumber:
                operand = CpuOperand.LiteralOf(RenderDecimal(match.BitNumber));
                return true;
            case ConditionLoweringArgumentKind.LeftMemoryOperand:
                if (match.LeftMemoryOperand is null)
                {
                    problem = PackProblem(string.Concat(
                        "Lowering rule '", rule.Name, "' binds a memory operand without a memory left term."));
                    return false;
                }

                operand = match.LeftMemoryOperand;
                return true;
            case ConditionLoweringArgumentKind.FixedImmediate:
                if (!argument.FixedImmediate.HasValue)
                {
                    problem = PackProblem(string.Concat(
                        "Lowering rule '", rule.Name, "' fixes a missing immediate value."));
                    return false;
                }

                operand = CpuOperand.LiteralOf(RenderDecimal(argument.FixedImmediate.Value));
                return true;
            default:
                problem = PackProblem(string.Concat(
                    "Lowering rule '", rule.Name, "' carries an unknown argument kind."));
                return false;
        }
    }

    private static bool TryBuildBranch(
        ConditionLoweringRule rule,
        InstructionReference reference,
        string branchConditionName,
        string targetSymbol,
        ResolvedCpuPack pack,
        out CpuInstructionNode? node,
        out Diagnostic? problem)
    {
        node = null;
        problem = null;

        if (!pack.TryFindInstruction(reference, out var definition) || definition is null)
        {
            problem = PackProblem(string.Concat(
                "Instruction '", reference.ToString(), "' is not defined by pack '", pack.PackId.Value, "'."));
            return false;
        }

        if (definition.Expansion is not null)
        {
            problem = PackProblem(string.Concat(
                "Instruction '", definition.Mnemonic, "' is synthetic and has no lowering-time size."));
            return false;
        }

        string? condition = null;
        for (var index = 0; index < pack.ConditionCodes.Count; index++)
        {
            if (AsciiMnemonic.Equals(pack.ConditionCodes[index].Name, branchConditionName))
            {
                condition = pack.ConditionCodes[index].Name;
                break;
            }
        }

        if (condition is null)
        {
            problem = PackProblem(string.Concat(
                "Lowering rule '", rule.Name, "' branches on unknown condition '", branchConditionName, "'."));
            return false;
        }

        var operands = new CpuOperand[definition.Operands.Count];
        for (var index = 0; index < definition.Operands.Count; index++)
        {
            var pattern = definition.Operands[index];
            if (pattern.ValueKind == CpuOperandValueKind.Condition
                && pattern.FixedRegister is null
                && (pattern.FixedCondition is null || AsciiMnemonic.Equals(pattern.FixedCondition, condition)))
            {
                operands[index] = CpuOperand.Condition(condition);
            }
            else if ((pattern.ValueKind == CpuOperandValueKind.Integer || pattern.ValueKind == CpuOperandValueKind.Address)
                && pattern.FixedRegister is null
                && pattern.FixedCondition is null)
            {
                operands[index] = CpuOperand.Symbol(targetSymbol);
            }
            else
            {
                problem = PackProblem(string.Concat(
                    "Lowering rule '", rule.Name, "' uses branch '", reference.ToString(),
                    "', which has an unfillable operand shape."));
                node = null;
                return false;
            }
        }

        node = new CpuInstructionNode(reference, operands, RenderSourceText(definition.Mnemonic, operands));
        return true;
    }

    private static bool TryFindRangeRule(ResolvedCpuPack pack, string mnemonic, out BranchRangeRule? range)
    {
        // Branch kinds bind to instruction mnemonics exactly: the E7 table is
        // keyed by the same names the branch references carry.
        for (var index = 0; index < pack.BranchRules.Count; index++)
        {
            if (string.Equals(pack.BranchRules[index].BranchKind, mnemonic, StringComparison.Ordinal))
            {
                range = pack.BranchRules[index];
                return true;
            }
        }

        range = null;
        return false;
    }

    private static Diagnostic RelativeError(
        ConditionLoweringRule rule,
        string mnemonic,
        int relativeSize,
        PackLoweringSite site,
        int[] sizes,
        BranchRangeRule range)
    {
        // Report the first failing branch position against its own target;
        // positions share the range but not the target.
        var layout = LayoutPositions(rule, sizes, relativeSize, site);
        for (var position = 0; position < layout.Sites.Length; position++)
        {
            var target = layout.Chained[position] ? layout.Sites[position + 1] : site.TargetAddress;
            var displacement = target - (layout.Sites[position] + relativeSize);
            if (!range.Reaches(displacement))
            {
                return RelativeError(mnemonic, target, layout.Sites[position], displacement, range);
            }
        }

        var last = layout.Sites.Length - 1;
        var fallback = site.TargetAddress - (layout.Sites[last] + relativeSize);
        return RelativeError(mnemonic, site.TargetAddress, layout.Sites[last], fallback, range);
    }

    private static Diagnostic RelativeError(string mnemonic, int target, int site, int displacement, BranchRangeRule range) =>
        new(Code(RelativeErrorCode), null, string.Concat(
            RelativeErrorMessage, ": branch '", mnemonic, "' cannot reach ",
            target.ToString(CultureInfo.InvariantCulture), " from ",
            site.ToString(CultureInfo.InvariantCulture), " (displacement ",
            displacement.ToString(CultureInfo.InvariantCulture), " exceeds ",
            range.MinDisplacement.ToString(CultureInfo.InvariantCulture), "..",
            range.MaxDisplacement.ToString(CultureInfo.InvariantCulture), ")."));

    private static Diagnostic NoRule(CpuConditionNode condition)
    {
        if (condition.IsOperator)
        {
            return PackProblem(string.Concat(
                "No lowering rule covers '", condition.Operator!.Value.ToString(), "' conditions."));
        }

        return condition.Term!.Kind switch
        {
            CpuConditionTermKind.Name => PackProblem(string.Concat(
                "No lowering rule covers bare condition '", condition.Term.Name, "'.")),
            CpuConditionTermKind.Number => PackProblem("No lowering rule covers constant conditions."),
            _ => PackProblem("No lowering rule covers current-address conditions."),
        };
    }

    private static Diagnostic OutOfRange(uint value, int widthBits) =>
        new(Code(OutOfRangeCode), null, string.Concat(
            OutOfRangeMessage, ": condition value ",
            value.ToString(CultureInfo.InvariantCulture),
            " does not fit ",
            widthBits.ToString(CultureInfo.InvariantCulture),
            " bits."));

    private static PackLoweringResult Fail(PackLoweringSite site, Diagnostic diagnostic) =>
        new(Array.Empty<CpuInstructionNode>(), site.Provenance, new[] { diagnostic });

    private static Diagnostic PackProblem(string message) => new(Code(PackDiagnosticCodes.SchemaViolation), null, message);

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException(string.Concat("The diagnostic code '", value, "' is malformed."));
        }

        return code;
    }

    private static CpuOperandLiteral RenderDecimal(uint value)
    {
        // Values without a source spelling (split bytes, adjusted immediates,
        // non-literal expressions, bit numbers, fixed immediates) render as
        // derived decimals so E6 notation-dependent rules fail closed on them.
        var text = value.ToString(CultureInfo.InvariantCulture);
        return new CpuOperandLiteral(value, text, 10, text.Length, false, false, CpuLiteralProvenance.Derived);
    }

    private static string RenderSourceText(string mnemonic, IReadOnlyList<CpuOperand> operands)
    {
        if (operands.Count == 0)
        {
            return mnemonic;
        }

        var text = mnemonic;
        for (var index = 0; index < operands.Count; index++)
        {
            var rendered = operands[index].Kind switch
            {
                CpuOperandKind.Literal => operands[index].Literal!.OriginalText,
                _ => operands[index].Text ?? string.Empty,
            };
            text = string.Concat(text, index == 0 ? " " : ", ", rendered);
        }

        return text;
    }

    private sealed class RuleMatch
    {
        internal RuleMatch(
            ConditionLoweringRule rule,
            RegisterDefinition? left,
            CpuOperand? leftMemoryOperand,
            RegisterDefinition? rightRegister,
            uint right,
            uint bitNumber,
            CpuOperandLiteral? literal)
        {
            Rule = rule;
            Left = left;
            LeftMemoryOperand = leftMemoryOperand;
            RightRegister = rightRegister;
            Right = right;
            BitNumber = bitNumber;
            Literal = literal;
        }

        internal ConditionLoweringRule Rule { get; }

        internal RegisterDefinition? Left { get; }

        internal CpuOperand? LeftMemoryOperand { get; }

        internal RegisterDefinition? RightRegister { get; }

        internal uint Right { get; }

        internal uint BitNumber { get; }

        internal CpuOperandLiteral? Literal { get; }
    }

    private readonly struct OverflowShape
    {
        internal OverflowShape(uint value, int widthBits)
        {
            Value = value;
            WidthBits = widthBits;
        }

        internal uint Value { get; }

        internal int WidthBits { get; }
    }

    private sealed class BranchLayout
    {
        internal BranchLayout(int[] sites, bool[] chained, bool[] fallThrough, int sequenceEndAddress)
        {
            Sites = sites;
            Chained = chained;
            FallThrough = fallThrough;
            SequenceEndAddress = sequenceEndAddress;
        }

        internal int[] Sites { get; }

        internal bool[] Chained { get; }

        internal bool[] FallThrough { get; }

        internal int SequenceEndAddress { get; }
    }
}
