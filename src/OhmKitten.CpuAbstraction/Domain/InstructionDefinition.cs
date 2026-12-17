namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One instruction definition of a pack: mnemonic, operand patterns, encoding rule, optional synthesis sequence (E5), subset membership (E9), undefined-instruction status (item 5), and an optional encoder-plugin escape reference (§2.4).</summary>
public sealed class InstructionDefinition : IEquatable<InstructionDefinition>
{
    private readonly string? _mnemonic;
    private readonly string? _encoderPluginId;
    private readonly string? _evidenceSource;
    private readonly OperandPattern[] _operands;
    private readonly CpuSubsetId[] _subsets;
    private readonly CpuRevisionId[] _applicableRevisions;

    public InstructionDefinition(
        string mnemonic,
        IReadOnlyList<OperandPattern> operands,
        EncodingRule encoding,
        SynthesisSequence? expansion,
        IReadOnlyList<CpuSubsetId> subsets,
        InstructionStatus status,
        IReadOnlyList<CpuRevisionId> applicableRevisions,
        EvidenceConfidence confidence,
        string? encoderPluginId)
        : this(
            mnemonic,
            operands,
            encoding,
            expansion,
            subsets,
            status,
            applicableRevisions,
            confidence,
            encoderPluginId,
            null)
    {
    }

    public InstructionDefinition(
        string mnemonic,
        IReadOnlyList<OperandPattern> operands,
        EncodingRule encoding,
        SynthesisSequence? expansion,
        IReadOnlyList<CpuSubsetId> subsets,
        InstructionStatus status,
        IReadOnlyList<CpuRevisionId> applicableRevisions,
        EvidenceConfidence confidence,
        string? encoderPluginId,
        string? evidenceSource)
    {
        ArgumentNullException.ThrowIfNull(mnemonic);
        ArgumentNullException.ThrowIfNull(operands);
        ArgumentNullException.ThrowIfNull(encoding);
        ArgumentNullException.ThrowIfNull(subsets);
        ArgumentNullException.ThrowIfNull(applicableRevisions);

        _mnemonic = mnemonic;
        _encoderPluginId = encoderPluginId;
        _evidenceSource = evidenceSource;
        _operands = CopyOf(operands);
        _subsets = CopyOf(subsets);
        _applicableRevisions = CopyOf(applicableRevisions);
        Encoding = encoding;
        Expansion = expansion;
        Status = status;
        Confidence = confidence;
    }

    public string Mnemonic => _mnemonic ?? string.Empty;

    public IReadOnlyList<OperandPattern> Operands => _operands;

    public EncodingRule Encoding { get; }

    public SynthesisSequence? Expansion { get; }

    public IReadOnlyList<CpuSubsetId> Subsets => _subsets;

    public InstructionStatus Status { get; }

    public IReadOnlyList<CpuRevisionId> ApplicableRevisions => _applicableRevisions;

    public EvidenceConfidence Confidence { get; }

    /// <summary>The encoder-plugin escape (§2.4) for this instruction, or null when the declarative rule stands alone.</summary>
    public string? EncoderPluginId => _encoderPluginId;

    /// <summary>Human-readable evidence citation (e.g., vendor manual, OBJ offset, or §D.2 pending note), or null when omitted.</summary>
    public string? EvidenceSource => _evidenceSource;

    public bool IsNative => Expansion is null;

    public bool IsValid
    {
        get
        {
            // Native definitions encode directly from their rule; synthetic
            // ones expand instead, so they carry the canonical empty rule and
            // no dead data the encoder would silently ignore (kk OHM-0021).
            var ruleFits = Expansion is null ? Encoding.IsValid : Encoding.Words.Count == 0;
            if (string.IsNullOrWhiteSpace(_mnemonic)
                || !ruleFits
                || (Expansion is not null && !Expansion.IsValid)
                || !IsKnownStatus(Status)
                || !IsKnownConfidence(Confidence)
                || (_encoderPluginId is not null && string.IsNullOrWhiteSpace(_encoderPluginId)))
            {
                return false;
            }

            for (var index = 0; index < _operands.Length; index++)
            {
                if (_operands[index] is null || !_operands[index].IsValid)
                {
                    return false;
                }
            }

            for (var index = 0; index < _subsets.Length; index++)
            {
                if (!_subsets[index].IsValid)
                {
                    return false;
                }
            }

            for (var index = 0; index < _applicableRevisions.Length; index++)
            {
                if (!_applicableRevisions[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(InstructionDefinition? other)
    {
        if (other is null
            || !string.Equals(_mnemonic, other._mnemonic, StringComparison.Ordinal)
            || !Encoding.Equals(other.Encoding)
            || Status != other.Status
            || Confidence != other.Confidence
            || !string.Equals(_encoderPluginId, other._encoderPluginId, StringComparison.Ordinal)
            || !string.Equals(_evidenceSource, other._evidenceSource, StringComparison.Ordinal)
            || _operands.Length != other._operands.Length
            || _subsets.Length != other._subsets.Length
            || _applicableRevisions.Length != other._applicableRevisions.Length)
        {
            return false;
        }

        if (Expansion is null != (other.Expansion is null))
        {
            return false;
        }

        if (Expansion is not null && !Expansion.Equals(other.Expansion))
        {
            return false;
        }

        for (var index = 0; index < _operands.Length; index++)
        {
            if (!_operands[index].Equals(other._operands[index]))
            {
                return false;
            }
        }

        for (var index = 0; index < _subsets.Length; index++)
        {
            if (!_subsets[index].Equals(other._subsets[index]))
            {
                return false;
            }
        }

        for (var index = 0; index < _applicableRevisions.Length; index++)
        {
            if (!_applicableRevisions[index].Equals(other._applicableRevisions[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is InstructionDefinition other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_mnemonic);
        hash.Add(Encoding);
        hash.Add(Expansion);
        hash.Add(Status);
        hash.Add(Confidence);
        hash.Add(_encoderPluginId);
        hash.Add(_evidenceSource);
        for (var index = 0; index < _operands.Length; index++)
        {
            hash.Add(_operands[index]);
        }

        for (var index = 0; index < _subsets.Length; index++)
        {
            hash.Add(_subsets[index]);
        }

        for (var index = 0; index < _applicableRevisions.Length; index++)
        {
            hash.Add(_applicableRevisions[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(InstructionDefinition? left, InstructionDefinition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(InstructionDefinition? left, InstructionDefinition? right) => !(left == right);

    private static bool IsKnownStatus(InstructionStatus status) =>
        status is InstructionStatus.Documented
            or InstructionStatus.VendorReserved
            or InstructionStatus.EmpiricallyStable
            or InstructionStatus.RevisionDependent
            or InstructionStatus.Unstable
            or InstructionStatus.Trap;

    private static bool IsKnownConfidence(EvidenceConfidence confidence) =>
        confidence is EvidenceConfidence.Unverified
            or EvidenceConfidence.SingleSource
            or EvidenceConfidence.Corroborated
            or EvidenceConfidence.Documented;

    private static OperandPattern[] CopyOf(IReadOnlyList<OperandPattern> source)
    {
        var copy = new OperandPattern[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

    private static CpuSubsetId[] CopyOf(IReadOnlyList<CpuSubsetId> source)
    {
        var copy = new CpuSubsetId[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

    private static CpuRevisionId[] CopyOf(IReadOnlyList<CpuRevisionId> source)
    {
        var copy = new CpuRevisionId[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
