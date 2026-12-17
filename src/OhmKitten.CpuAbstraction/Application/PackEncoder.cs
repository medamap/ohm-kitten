using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// The generic pack-driven encoder: the first <see cref="IPackEncoder"/>
/// implementation. Applies one E6 notation-dependent rewrite at the top level,
/// then interprets one instruction's declarative encoding rule (E1 field
/// composition, E2 multi-word emission, E4 state gating) and, for extended
/// instructions, expands the E5 synthesis sequence recursively, so the pass-1
/// size query and the pass-2 emission travel the same method and always agree.
/// Stateless and thread-safe; diagnostics carry no source location because the
/// session re-anchors positions through provenance.
/// </summary>
internal sealed class PackEncoder : IPackEncoder
{
    private const string OutOfRangeCode = "OHM-GEN-003";
    private const string OutOfRangeMessage = "Out of renge";

    /// <summary>
    /// The bytes <see cref="Encode"/> emits for the same inputs, or zero when
    /// encoding would fail. Zero is fail-closed, never a guess: without a
    /// diagnostics channel the size query reports nothing encodable.
    /// </summary>
    public int GetSizeBytes(CpuInstructionNode node, CpuResolvedOperands operands, ResolvedCpuPack pack, CpuAssemblyState state)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(operands);
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(state);

        var bytes = new List<byte>();
        return TryEncode(node.Reference, operands, pack, state, 0, allowOptimization: true, bytes, out _) ? bytes.Count : 0;
    }

    /// <summary>
    /// Emits one instruction's bytes. Failures carry no bytes and at least one
    /// diagnostic; only user values overflowing their field report
    /// OHM-GEN-003, while pack, state, and reference inconsistencies report
    /// OHM-PCK-001, the same code the loader uses.
    /// </summary>
    public PackEncodeResult Encode(CpuInstructionNode node, CpuResolvedOperands operands, ResolvedCpuPack pack, CpuAssemblyState state)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(operands);
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(state);

        var bytes = new List<byte>();
        if (!TryEncode(node.Reference, operands, pack, state, 0, allowOptimization: true, bytes, out var diagnostic))
        {
            return new PackEncodeResult(Array.Empty<byte>(), new[] { diagnostic!.Value });
        }

        return new PackEncodeResult(bytes, Array.Empty<Diagnostic>());
    }

    private static bool TryEncode(
        InstructionReference reference,
        CpuResolvedOperands operands,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        int depth,
        bool allowOptimization,
        List<byte> bytes,
        out Diagnostic? diagnostic)
    {
        diagnostic = null;

        // A cycle-free pack visits each definition at most once per expansion
        // path, so a deeper descent proves a hand-built synthesis cycle. The
        // loader rejects cycles for resolved packs; this guards the rest.
        if (depth > pack.Instructions.Count)
        {
            diagnostic = PackProblem(string.Concat(
                "Instruction '", reference.ToString(), "' expands through itself (synthesis cycle)."));
            return false;
        }

        if (!pack.TryFindInstruction(reference, out var definition) || definition is null)
        {
            diagnostic = PackProblem(string.Concat(
                "Instruction '", reference.ToString(), "' is not defined by pack '", pack.PackId.Value, "'."));
            return false;
        }

        if (definition.EncoderPluginId is not null)
        {
            diagnostic = PackProblem(string.Concat(
                "Instruction '", definition.Mnemonic, "' needs encoder plugin '", definition.EncoderPluginId,
                "', which this session does not provide."));
            return false;
        }

        if (operands.Operands.Count != definition.Operands.Count)
        {
            diagnostic = PackProblem(string.Concat(
                "Instruction '", definition.Mnemonic, "' takes ",
                definition.Operands.Count.ToString(CultureInfo.InvariantCulture),
                " operands but ",
                operands.Operands.Count.ToString(CultureInfo.InvariantCulture),
                " were resolved."));
            return false;
        }

        // E6 fires here, after the session's operand count proved consistent
        // and before expansion or emission, so both the size query and the
        // emission rewrite the same way (design v1.0 §1.1 step 4: pass 1
        // fixes the notation-dependent length). Once a rule fires, its
        // replacement and replacement expansion run with allowOptimization=false
        // so rules cannot chain or cycle. Synthetic instruction expansions
        // propagate allowOptimization so steps whose trigger operand traces
        // back to a source literal via OuterOperand still fire E6, while
        // FixedValue/derived operands (Literal == null or Derived) fail closed.
        if (allowOptimization && TryFindFiringRule(pack, reference, operands, out var rule) && rule is not null)
        {
            if (rule.ReplacementExpansion is not null)
            {
                return TryExpand(definition, rule.ReplacementExpansion, operands, pack, state, depth, allowOptimization: false, bytes, out diagnostic);
            }

            return TryEncode(
                rule.Replacement,
                WithoutOperand(operands, rule.TriggerOperandIndex),
                pack,
                state,
                depth + 1,
                allowOptimization: false,
                bytes,
                out diagnostic);
        }

        if (definition.Expansion is not null)
        {
            // Loader-resolved packs only accept the canonical empty rule
            // here; refuse hand-built ballast loudly instead of ignoring it.
            if (definition.Encoding.Words.Count != 0)
            {
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' is synthetic and must not carry an encoding rule."));
                return false;
            }

            return TryExpand(definition, definition.Expansion, operands, pack, state, depth, allowOptimization, bytes, out diagnostic);
        }

        return TryEmitRule(definition, operands, pack, state, bytes, out diagnostic);
    }

    private static bool TryFindFiringRule(
        ResolvedCpuPack pack,
        InstructionReference reference,
        CpuResolvedOperands operands,
        out NotationOptimizationRule? rule)
    {
        for (var index = 0; index < pack.OptimizationRules.Count; index++)
        {
            var candidate = pack.OptimizationRules[index];
            if (candidate is null || !IsTriggerMatch(candidate, reference, operands))
            {
                continue;
            }

            rule = candidate;
            return true;
        }

        rule = null;
        return false;
    }

    private static bool IsTriggerMatch(NotationOptimizationRule rule, InstructionReference reference, CpuResolvedOperands operands)
    {
        if (!AsciiMnemonic.Equals(rule.Trigger.Mnemonic, reference.Mnemonic)
            || rule.Trigger.PatternIndex != reference.PatternIndex
            || rule.TriggerOperandIndex >= operands.Operands.Count)
        {
            return false;
        }

        var operand = operands.Operands[rule.TriggerOperandIndex];
        if (operand is null
            || operand.Kind != CpuResolvedOperandKind.Integer
            || operand.Literal is null
            || !operand.Literal.IsSourceLiteral
            || rule.RequiredValue < 0
            || operand.Value != (uint)rule.RequiredValue
            || operand.Literal.Value != operand.Value)
        {
            return false;
        }

        return operand.Literal.Satisfies(rule.Notation);
    }

    private static CpuResolvedOperands WithoutOperand(CpuResolvedOperands operands, int drop)
    {
        var kept = new CpuResolvedOperand[operands.Operands.Count - 1];
        var slot = 0;
        for (var index = 0; index < operands.Operands.Count; index++)
        {
            if (index == drop)
            {
                continue;
            }

            kept[slot] = operands.Operands[index];
            slot++;
        }

        return new CpuResolvedOperands(kept);
    }

    private static bool TryExpand(
        InstructionDefinition definition,
        SynthesisSequence expansion,
        CpuResolvedOperands operands,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        int depth,
        bool allowOptimization,
        List<byte> bytes,
        out Diagnostic? diagnostic)
    {
        diagnostic = null;

        for (var step = 0; step < expansion.Steps.Count; step++)
        {
            var current = expansion.Steps[step];
            if (current is null)
            {
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' has a missing expansion step ",
                    step.ToString(CultureInfo.InvariantCulture), "."));
                return false;
            }

            var child = new CpuResolvedOperand[current.Arguments.Count];
            for (var index = 0; index < current.Arguments.Count; index++)
            {
                if (!TryBindArgument(definition, current.Arguments[index], index, operands, pack, out child[index], out diagnostic))
                {
                    return false;
                }
            }

            if (!TryEncode(current.Target, new CpuResolvedOperands(child), pack, state, depth + 1, allowOptimization, bytes, out diagnostic))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryBindArgument(
        InstructionDefinition definition,
        SynthesisArgument? argument,
        int position,
        CpuResolvedOperands operands,
        ResolvedCpuPack pack,
        out CpuResolvedOperand bound,
        out Diagnostic? diagnostic)
    {
        bound = CpuResolvedOperand.Integer(0, null);
        diagnostic = null;

        if (argument is null)
        {
            diagnostic = PackProblem(string.Concat(
                "Instruction '", definition.Mnemonic, "' has a missing expansion argument ",
                position.ToString(CultureInfo.InvariantCulture), "."));
            return false;
        }

        switch (argument.Kind)
        {
            case SynthesisArgumentKind.OuterOperand:
                if (argument.OuterOperandIndex < 0 || argument.OuterOperandIndex >= operands.Operands.Count)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' binds missing outer operand ",
                        argument.OuterOperandIndex.ToString(CultureInfo.InvariantCulture), "."));
                    return false;
                }

                bound = operands.Operands[argument.OuterOperandIndex];
                if (bound is null)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' binds missing outer operand ",
                        argument.OuterOperandIndex.ToString(CultureInfo.InvariantCulture), "."));
                    return false;
                }

                return true;
            case SynthesisArgumentKind.FixedRegister:
                if (argument.FixedRegister is null
                    || !pack.TryFindRegister(argument.FixedRegister, out var register)
                    || register is null)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' fixes unknown register '",
                        argument.FixedRegister ?? string.Empty, "'."));
                    return false;
                }

                if (register.Code < 0)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' fixes register '", register.Name,
                        "', which has a negative encoding code."));
                    return false;
                }

                bound = CpuResolvedOperand.RegisterCode((uint)register.Code);
                return true;
            case SynthesisArgumentKind.FixedValue:
                if (argument.FixedValue < 0)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' fixes a negative value ",
                        argument.FixedValue.ToString(CultureInfo.InvariantCulture), "."));
                    return false;
                }

                bound = CpuResolvedOperand.Integer((uint)argument.FixedValue, null);
                return true;
            default:
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' carries an unknown expansion argument kind."));
                return false;
        }
    }

    private static bool TryEmitRule(
        InstructionDefinition definition,
        CpuResolvedOperands operands,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        List<byte> bytes,
        out Diagnostic? diagnostic)
    {
        diagnostic = null;

        if (!pack.AddressModel.Endianness.IsValid)
        {
            diagnostic = PackProblem(string.Concat("Pack '", pack.PackId.Value, "' has no valid byte order."));
            return false;
        }

        var rule = definition.Encoding;
        for (var index = 0; index < rule.Words.Count; index++)
        {
            var word = rule.Words[index];
            if (word is null || !word.IsValid)
            {
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' has a malformed encoding word."));
                return false;
            }

            if (!word.IsPresentIn(state))
            {
                continue;
            }

            // Only the widths the endianness schema orders (8/16/32/64) have a
            // defined byte sequence; anything else stays undecided, not guessed.
            if (word.SizeBytes is not (1 or 2 or 4 or 8))
            {
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' uses ",
                    word.WidthBits.ToString(CultureInfo.InvariantCulture),
                    "-bit words, which carry no pack byte order."));
                return false;
            }

            if (!TryComposeWord(definition, word, operands, pack, state, out var value, out diagnostic))
            {
                return false;
            }

            AppendWord(word, value, pack.AddressModel.Endianness, bytes);
        }

        return true;
    }

    private static bool TryComposeWord(
        InstructionDefinition definition,
        EncodingWord word,
        CpuResolvedOperands operands,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        out ulong value,
        out Diagnostic? diagnostic)
    {
        value = 0;
        diagnostic = null;

        for (var index = 0; index < word.Fields.Count; index++)
        {
            var field = word.Fields[index];
            if (field is null || !field.IsValid)
            {
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' has a malformed encoding field."));
                return false;
            }

            if (!TryFieldValue(definition, field, operands, pack, state, out var bits, out diagnostic))
            {
                return false;
            }

            value |= bits << field.BitOffset;
        }

        return true;
    }

    private static bool TryFieldValue(
        InstructionDefinition definition,
        EncodingField field,
        CpuResolvedOperands operands,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        out ulong bits,
        out Diagnostic? diagnostic)
    {
        bits = 0;
        diagnostic = null;

        switch (field.Source.Kind)
        {
            case FieldValueSourceKind.Fixed:
                if (!Fits(field.Source.FixedBits, field.BitWidth))
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' fixes field '", field.Name, "' to ",
                        field.Source.FixedBits.ToString(CultureInfo.InvariantCulture), " beyond its ",
                        field.BitWidth.ToString(CultureInfo.InvariantCulture), " bits."));
                    return false;
                }

                bits = field.Source.FixedBits;
                return true;
            case FieldValueSourceKind.Operand:
                if (field.Source.OperandIndex < 0 || field.Source.OperandIndex >= operands.Operands.Count)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' binds field '", field.Name, "' to missing operand ",
                        field.Source.OperandIndex.ToString(CultureInfo.InvariantCulture), "."));
                    return false;
                }

                var operand = operands.Operands[field.Source.OperandIndex];
                if (operand is null)
                {
                    diagnostic = PackProblem(string.Concat(
                        "Instruction '", definition.Mnemonic, "' binds field '", field.Name, "' to missing operand ",
                        field.Source.OperandIndex.ToString(CultureInfo.InvariantCulture), "."));
                    return false;
                }

                // Packing uses the resolved value only; its kind guided the
                // session, and its literal notation already fueled the E6
                // rewrite at the TryEncode entry, not here.
                if (!Fits(operand.Value, field.BitWidth))
                {
                    diagnostic = OutOfRange(field.Source.OperandIndex, operand.Value, field.BitWidth);
                    return false;
                }

                bits = operand.Value;
                return true;
            case FieldValueSourceKind.State:
                return TryStateValue(definition, field, pack, state, out bits, out diagnostic);
            default:
                diagnostic = PackProblem(string.Concat(
                    "Instruction '", definition.Mnemonic, "' reads field '", field.Name, "' from an unknown source kind."));
                return false;
        }
    }

    private static bool TryStateValue(
        InstructionDefinition definition,
        EncodingField field,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        out ulong bits,
        out Diagnostic? diagnostic)
    {
        bits = 0;
        diagnostic = null;

        var variableName = field.Source.StateVariable;
        if (variableName is null
            || !pack.TryFindStateVariable(variableName, out var variable)
            || variable is null)
        {
            diagnostic = PackProblem(string.Concat(
                "Instruction '", definition.Mnemonic, "' reads unknown state variable '",
                variableName ?? string.Empty, "'."));
            return false;
        }

        if (!state.TryGetValue(variable.Name, out var current))
        {
            diagnostic = PackProblem(string.Concat(
                "The assembler state holds no value for '", variable.Name, "'."));
            return false;
        }

        // State values are pack-defined names, so the field takes the current
        // value's ordinal within the declared vocabulary: the only bit mapping
        // the data alone determines.
        var index = IndexOf(variable.PossibleValues, current);
        if (index < 0)
        {
            diagnostic = PackProblem(string.Concat(
                "The assembler state holds unknown value '", current, "' for '", variable.Name, "'."));
            return false;
        }

        if (!Fits((uint)index, field.BitWidth))
        {
            diagnostic = PackProblem(string.Concat(
                "State '", variable.Name, "' value '", current, "' does not fit ",
                field.BitWidth.ToString(CultureInfo.InvariantCulture), " bits."));
            return false;
        }

        bits = (uint)index;
        return true;
    }

    private static void AppendWord(EncodingWord word, ulong value, PackEndianness endianness, List<byte> bytes)
    {
        switch (word.SizeBytes)
        {
            case 1:
                bytes.Add((byte)value);
                break;
            case 2:
                AppendOrdered(bytes, value, endianness.ByteOrder16);
                break;
            case 4:
                AppendOrdered(bytes, value, endianness.Expand32());
                break;
            default:
                AppendOrdered(bytes, value, endianness.Expand64());
                break;
        }
    }

    private static void AppendOrdered(List<byte> bytes, ulong value, IReadOnlyList<int> order)
    {
        for (var index = 0; index < order.Count; index++)
        {
            bytes.Add((byte)(value >> (8 * order[index])));
        }
    }

    private static int IndexOf(IReadOnlyList<string> values, string wanted)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (string.Equals(values[index], wanted, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool Fits(uint value, int widthBits) => widthBits >= 32 || value < (1u << widthBits);

    private static Diagnostic PackProblem(string message) => new(Code(PackDiagnosticCodes.SchemaViolation), null, message);

    private static Diagnostic OutOfRange(int operandIndex, uint value, int widthBits) =>
        new(Code(OutOfRangeCode), null, string.Concat(
            OutOfRangeMessage, ": operand ",
            operandIndex.ToString(CultureInfo.InvariantCulture),
            " value ",
            value.ToString(CultureInfo.InvariantCulture),
            " does not fit ",
            widthBits.ToString(CultureInfo.InvariantCulture),
            " bits."));

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException(string.Concat("The diagnostic code '", value, "' is malformed."));
        }

        return code;
    }
}
