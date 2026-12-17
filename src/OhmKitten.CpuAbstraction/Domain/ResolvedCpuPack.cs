namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// A fully resolved pack: inheritance already applied at load time, so runtime
/// interpretation never walks a chain (addendum §2.3). Only the pack loader
/// builds these; interpretation contracts consume them.
/// </summary>
public sealed class ResolvedCpuPack : IEquatable<ResolvedCpuPack>
{
    private readonly CpuPackId[] _provenance;
    private readonly RegisterDefinition[] _registers;
    private readonly ConditionCodeDefinition[] _conditionCodes;
    private readonly CpuSubsetId[] _subsets;
    private readonly AddressingModeDefinition[] _addressingModes;
    private readonly InstructionDefinition[] _instructions;
    private readonly AssemblerStateVariable[] _stateVariables;
    private readonly StateTransition[] _stateTransitions;
    private readonly NotationOptimizationRule[] _optimizationRules;
    private readonly BranchRangeRule[] _branchRules;
    private readonly ConditionLoweringRule[] _loweringRules;
    private readonly CpuDiagnosticDefinition[] _diagnostics;
    private readonly DialectMapping[] _dialectMappings;
    private readonly ExtendedNotationRule[] _extendedNotations;
    private readonly string[] _multiOperandMnemonics;
    private readonly ChainedThreeOperandRule[] _chainedThreeOperandRules;

    public ResolvedCpuPack(
        CpuPackId packId,
        IReadOnlyList<CpuPackId> provenance,
        CpuSubsetId ownSubset,
        AddressModel addressModel,
        IReadOnlyList<RegisterDefinition> registers,
        IReadOnlyList<ConditionCodeDefinition> conditionCodes,
        IReadOnlyList<CpuSubsetId> subsets,
        IReadOnlyList<AddressingModeDefinition> addressingModes,
        IReadOnlyList<InstructionDefinition> instructions,
        IReadOnlyList<AssemblerStateVariable> stateVariables,
        IReadOnlyList<StateTransition> stateTransitions,
        IReadOnlyList<NotationOptimizationRule> optimizationRules,
        IReadOnlyList<BranchRangeRule> branchRules,
        IReadOnlyList<ConditionLoweringRule> loweringRules,
        IReadOnlyList<CpuDiagnosticDefinition> diagnostics,
        IReadOnlyList<DialectMapping> dialectMappings,
        IReadOnlyList<ExtendedNotationRule> extendedNotations,
        PackVerificationKit verificationKit,
        IReadOnlyList<string>? multiOperandMnemonics = null,
        IReadOnlyList<ChainedThreeOperandRule>? chainedThreeOperandRules = null)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(addressModel);
        ArgumentNullException.ThrowIfNull(registers);
        ArgumentNullException.ThrowIfNull(conditionCodes);
        ArgumentNullException.ThrowIfNull(subsets);
        ArgumentNullException.ThrowIfNull(addressingModes);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(stateVariables);
        ArgumentNullException.ThrowIfNull(stateTransitions);
        ArgumentNullException.ThrowIfNull(optimizationRules);
        ArgumentNullException.ThrowIfNull(branchRules);
        ArgumentNullException.ThrowIfNull(loweringRules);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(dialectMappings);
        ArgumentNullException.ThrowIfNull(extendedNotations);
        ArgumentNullException.ThrowIfNull(verificationKit);

        PackId = packId;
        OwnSubset = ownSubset;
        AddressModel = addressModel;
        VerificationKit = verificationKit;
        _provenance = CopyOf(provenance);
        _registers = CopyOf(registers);
        _conditionCodes = CopyOf(conditionCodes);
        _subsets = CopyOf(subsets);
        _addressingModes = CopyOf(addressingModes);
        _instructions = CopyOf(instructions);
        _stateVariables = CopyOf(stateVariables);
        _stateTransitions = CopyOf(stateTransitions);
        _optimizationRules = CopyOf(optimizationRules);
        _branchRules = CopyOf(branchRules);
        _loweringRules = CopyOf(loweringRules);
        _diagnostics = CopyOf(diagnostics);
        _dialectMappings = CopyOf(dialectMappings);
        _extendedNotations = CopyOf(extendedNotations);
        _multiOperandMnemonics = multiOperandMnemonics is null ? Array.Empty<string>() : CopyOf(multiOperandMnemonics);
        _chainedThreeOperandRules = chainedThreeOperandRules is null ? Array.Empty<ChainedThreeOperandRule>() : CopyOf(chainedThreeOperandRules);
    }

    public CpuPackId PackId { get; }

    /// <summary>The inheritance chain root-first, ending with this pack; kept for diagnostics and subset-default tracing.</summary>
    public IReadOnlyList<CpuPackId> Provenance => _provenance;

    public CpuSubsetId OwnSubset { get; }

    public AddressModel AddressModel { get; }

    public IReadOnlyList<RegisterDefinition> Registers => _registers;

    public IReadOnlyList<ConditionCodeDefinition> ConditionCodes => _conditionCodes;

    public IReadOnlyList<CpuSubsetId> Subsets => _subsets;

    public IReadOnlyList<AddressingModeDefinition> AddressingModes => _addressingModes;

    public IReadOnlyList<InstructionDefinition> Instructions => _instructions;

    public IReadOnlyList<AssemblerStateVariable> StateVariables => _stateVariables;

    public IReadOnlyList<StateTransition> StateTransitions => _stateTransitions;

    public IReadOnlyList<NotationOptimizationRule> OptimizationRules => _optimizationRules;

    public IReadOnlyList<BranchRangeRule> BranchRules => _branchRules;

    public IReadOnlyList<ConditionLoweringRule> LoweringRules => _loweringRules;

    public IReadOnlyList<CpuDiagnosticDefinition> Diagnostics => _diagnostics;

    public IReadOnlyList<DialectMapping> DialectMappings => _dialectMappings;

    public IReadOnlyList<ExtendedNotationRule> ExtendedNotations => _extendedNotations;

    /// <summary>Canonical mnemonics that accept a ',' or '/' separated list of unary operands expanded in order.</summary>
    public IReadOnlyList<string> MultiOperandMnemonics => _multiOperandMnemonics;

    /// <summary>Optional three-operand chained assignment rules (op1, pivot, op3 -> [pivot, op3], [op1, pivot]).</summary>
    public IReadOnlyList<ChainedThreeOperandRule> ChainedThreeOperandRules => _chainedThreeOperandRules;

    public PackVerificationKit VerificationKit { get; }

    /// <summary>Finds an instruction by mnemonic (ASCII match) plus pattern index.</summary>
    public bool TryFindInstruction(InstructionReference reference, out InstructionDefinition? definition)
    {
        var occurrence = 0;
        for (var index = 0; index < _instructions.Length; index++)
        {
            var candidate = _instructions[index];
            if (candidate is null || !AsciiMnemonic.Equals(candidate.Mnemonic, reference.Mnemonic))
            {
                continue;
            }

            if (occurrence == reference.PatternIndex)
            {
                definition = candidate;
                return true;
            }

            occurrence++;
        }

        definition = null;
        return false;
    }

    /// <summary>Finds a register by name or alias (ASCII match).</summary>
    public bool TryFindRegister(string name, out RegisterDefinition? register)
    {
        ArgumentNullException.ThrowIfNull(name);

        for (var index = 0; index < _registers.Length; index++)
        {
            var candidate = _registers[index];
            if (candidate is null)
            {
                continue;
            }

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

    /// <summary>Finds one pack-defined diagnostic by exact code (E8 lookup; the data form of design v1.0 §4.1 ICpuDiagnostics).</summary>
    public bool TryFindDiagnostic(string code, out CpuDiagnosticDefinition? diagnostic)
    {
        ArgumentNullException.ThrowIfNull(code);

        for (var index = 0; index < _diagnostics.Length; index++)
        {
            var candidate = _diagnostics[index];
            if (candidate is not null && string.Equals(candidate.Code, code, StringComparison.Ordinal))
            {
                diagnostic = candidate;
                return true;
            }
        }

        diagnostic = null;
        return false;
    }

    /// <summary>Finds an addressing mode by exact name.</summary>
    public bool TryFindAddressingMode(string name, out AddressingModeDefinition? mode)
    {
        ArgumentNullException.ThrowIfNull(name);

        for (var index = 0; index < _addressingModes.Length; index++)
        {
            var candidate = _addressingModes[index];
            if (candidate is not null && string.Equals(candidate.Name, name, StringComparison.Ordinal))
            {
                mode = candidate;
                return true;
            }
        }

        mode = null;
        return false;
    }

    /// <summary>Finds a state variable by exact name.</summary>
    public bool TryFindStateVariable(string name, out AssemblerStateVariable? variable)
    {
        ArgumentNullException.ThrowIfNull(name);

        for (var index = 0; index < _stateVariables.Length; index++)
        {
            var candidate = _stateVariables[index];
            if (candidate is not null && string.Equals(candidate.Name, name, StringComparison.Ordinal))
            {
                variable = candidate;
                return true;
            }
        }

        variable = null;
        return false;
    }

    public bool Equals(ResolvedCpuPack? other)
    {
        if (other is null
            || !PackId.Equals(other.PackId)
            || !OwnSubset.Equals(other.OwnSubset)
            || !AddressModel.Equals(other.AddressModel)
            || !VerificationKit.Equals(other.VerificationKit))
        {
            return false;
        }

        return SequenceEqual(_provenance, other._provenance)
            && SequenceEqual(_registers, other._registers)
            && SequenceEqual(_conditionCodes, other._conditionCodes)
            && SequenceEqual(_subsets, other._subsets)
            && SequenceEqual(_addressingModes, other._addressingModes)
            && SequenceEqual(_instructions, other._instructions)
            && SequenceEqual(_stateVariables, other._stateVariables)
            && SequenceEqual(_stateTransitions, other._stateTransitions)
            && SequenceEqual(_optimizationRules, other._optimizationRules)
            && SequenceEqual(_branchRules, other._branchRules)
            && SequenceEqual(_loweringRules, other._loweringRules)
            && SequenceEqual(_diagnostics, other._diagnostics)
            && SequenceEqual(_dialectMappings, other._dialectMappings)
            && SequenceEqual(_extendedNotations, other._extendedNotations)
            && SequenceEqual(_multiOperandMnemonics, other._multiOperandMnemonics)
            && SequenceEqual(_chainedThreeOperandRules, other._chainedThreeOperandRules);
    }

    public override bool Equals(object? obj) => obj is ResolvedCpuPack other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(PackId);
        hash.Add(OwnSubset);
        hash.Add(AddressModel);
        hash.Add(VerificationKit);
        AddSequence(ref hash, _provenance);
        AddSequence(ref hash, _registers);
        AddSequence(ref hash, _conditionCodes);
        AddSequence(ref hash, _subsets);
        AddSequence(ref hash, _addressingModes);
        AddSequence(ref hash, _instructions);
        AddSequence(ref hash, _stateVariables);
        AddSequence(ref hash, _stateTransitions);
        AddSequence(ref hash, _optimizationRules);
        AddSequence(ref hash, _branchRules);
        AddSequence(ref hash, _loweringRules);
        AddSequence(ref hash, _diagnostics);
        AddSequence(ref hash, _dialectMappings);
        AddSequence(ref hash, _extendedNotations);
        AddSequence(ref hash, _multiOperandMnemonics);
        AddSequence(ref hash, _chainedThreeOperandRules);
        return hash.ToHashCode();
    }

    public static bool operator ==(ResolvedCpuPack? left, ResolvedCpuPack? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ResolvedCpuPack? left, ResolvedCpuPack? right) => !(left == right);

    private static bool SequenceEqual<T>(T[] left, T[] right)
        where T : IEquatable<T>
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (var index = 0; index < left.Length; index++)
        {
            if (left[index] is null || !left[index].Equals(right[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static void AddSequence<T>(ref HashCode hash, T[] sequence)
    {
        for (var index = 0; index < sequence.Length; index++)
        {
            hash.Add(sequence[index]);
        }
    }

    private static T[] CopyOf<T>(IReadOnlyList<T> source)
    {
        var copy = new T[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
