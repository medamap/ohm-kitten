namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One authored CPU definition pack (addendum §2.1): identity, optional base
/// reference, the pack's own tables, and either full definitions (root packs)
/// or a delta (derived packs), plus the pack's verification kit (§4). Reading a
/// pack never follows inheritance; the loader resolves it into a
/// <see cref="ResolvedCpuPack"/>.
/// </summary>
public sealed class CpuPack : IEquatable<CpuPack>
{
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
    private readonly DeltaItem[] _delta;

    public CpuPack(
        CpuPackId packId,
        int formatVersion,
        CpuPackId? basePackId,
        CpuSubsetId ownSubset,
        AddressModel? addressModel,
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
        IReadOnlyList<DeltaItem> delta,
        PackVerificationKit verificationKit,
        IReadOnlyList<string>? multiOperandMnemonics = null,
        IReadOnlyList<ChainedThreeOperandRule>? chainedThreeOperandRules = null)
    {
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
        ArgumentNullException.ThrowIfNull(delta);
        ArgumentNullException.ThrowIfNull(verificationKit);

        PackId = packId;
        FormatVersion = formatVersion;
        BasePackId = basePackId;
        OwnSubset = ownSubset;
        AddressModel = addressModel;
        VerificationKit = verificationKit;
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
        _delta = CopyOf(delta);
    }

    public CpuPackId PackId { get; }

    public int FormatVersion { get; }

    public CpuPackId? BasePackId { get; }

    /// <summary>The subset this pack's own instructions belong to by default (E9).</summary>
    public CpuSubsetId OwnSubset { get; }

    public AddressModel? AddressModel { get; }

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

    public IReadOnlyList<DeltaItem> Delta => _delta;

    public PackVerificationKit VerificationKit { get; }

    public bool IsDerived => BasePackId.HasValue;

    public bool IsValid => PackId.IsValid && OwnSubset.IsValid && VerificationKit is not null;

    public bool Equals(CpuPack? other)
    {
        if (other is null
            || !PackId.Equals(other.PackId)
            || FormatVersion != other.FormatVersion
            || Nullable.Equals(BasePackId, other.BasePackId) == false
            || !OwnSubset.Equals(other.OwnSubset)
            || !NullableEquals(AddressModel, other.AddressModel)
            || !VerificationKit.Equals(other.VerificationKit))
        {
            return false;
        }

        return SequenceEqual(_registers, other._registers)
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
            && SequenceEqual(_chainedThreeOperandRules, other._chainedThreeOperandRules)
            && SequenceEqual(_delta, other._delta);
    }

    public override bool Equals(object? obj) => obj is CpuPack other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(PackId);
        hash.Add(FormatVersion);
        hash.Add(BasePackId);
        hash.Add(OwnSubset);
        hash.Add(AddressModel);
        hash.Add(VerificationKit);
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
        AddSequence(ref hash, _delta);
        return hash.ToHashCode();
    }

    public static bool operator ==(CpuPack? left, CpuPack? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuPack? left, CpuPack? right) => !(left == right);

    private static bool NullableEquals<T>(T? left, T? right)
        where T : class, IEquatable<T> =>
        left is null ? right is null : left.Equals(right);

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
