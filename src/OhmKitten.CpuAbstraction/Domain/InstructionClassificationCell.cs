namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One cell extracted from an appendix instruction classification table, carrying
/// its operand pair, raw table symbol, expansion classification, explicit byte-sequence
/// determination state, evidence confidence, and source provenance.
/// </summary>
public sealed class InstructionClassificationCell
{
    private readonly ClassificationMnemonicOverride[] _mnemonicOverrides;

    public InstructionClassificationCell(
        int rowIndex,
        int colIndex,
        string firstOperand,
        string secondOperand,
        string rawSymbol,
        InstructionExpansionKind classification,
        ByteSequenceStatus byteSequenceStatus,
        EvidenceConfidence evidenceConfidence,
        ClassificationTableProvenance provenance,
        IReadOnlyList<ClassificationMnemonicOverride>? mnemonicOverrides = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstOperand);
        ArgumentException.ThrowIfNullOrWhiteSpace(secondOperand);
        ArgumentNullException.ThrowIfNull(rawSymbol);

        RowIndex = rowIndex;
        ColIndex = colIndex;
        FirstOperand = firstOperand;
        SecondOperand = secondOperand;
        RawSymbol = rawSymbol;
        Classification = classification;
        ByteSequenceStatus = byteSequenceStatus;
        EvidenceConfidence = evidenceConfidence;
        Provenance = provenance;
        _mnemonicOverrides = mnemonicOverrides is null || mnemonicOverrides.Count == 0
            ? Array.Empty<ClassificationMnemonicOverride>()
            : mnemonicOverrides.ToArray();
    }

    public int RowIndex { get; }

    public int ColIndex { get; }

    public string FirstOperand { get; }

    public string SecondOperand { get; }

    public string RawSymbol { get; }

    public InstructionExpansionKind Classification { get; }

    public ByteSequenceStatus ByteSequenceStatus { get; }

    public EvidenceConfidence EvidenceConfidence { get; }

    public ClassificationTableProvenance Provenance { get; }

    public IReadOnlyList<ClassificationMnemonicOverride> MnemonicOverrides => _mnemonicOverrides;

    /// <summary>
    /// Resolves the effective classification and byte-sequence status for a specific mnemonic,
    /// applying any footnote-based per-mnemonic overrides.
    /// </summary>
    public (InstructionExpansionKind Classification, ByteSequenceStatus ByteSequenceStatus) ResolveForMnemonic(string mnemonic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mnemonic);

        for (var i = 0; i < _mnemonicOverrides.Length; i++)
        {
            if (string.Equals(_mnemonicOverrides[i].Mnemonic, mnemonic, StringComparison.OrdinalIgnoreCase))
            {
                return (_mnemonicOverrides[i].Classification, _mnemonicOverrides[i].ByteSequenceStatus);
            }
        }

        return (Classification, ByteSequenceStatus);
    }
}
