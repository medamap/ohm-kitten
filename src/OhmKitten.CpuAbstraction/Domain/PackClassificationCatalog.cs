namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Complete appendix instruction classification catalog for a CPU pack.
/// Consumed by downstream synthesis-harvesting stages to know which operand pairs
/// are native, unsupported, or awaiting synthesized instruction sequences.
/// </summary>
public sealed class PackClassificationCatalog
{
    private readonly InstructionClassificationTable[] _tables;

    public PackClassificationCatalog(
        CpuPackId packId,
        int formatVersion,
        string sourceUrl,
        string sourceArchiveId,
        string sourceSha256,
        string extractorScript,
        string legendBasis,
        IReadOnlyList<InstructionClassificationTable> tables)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceArchiveId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceSha256);
        ArgumentException.ThrowIfNullOrWhiteSpace(extractorScript);
        ArgumentException.ThrowIfNullOrWhiteSpace(legendBasis);
        ArgumentNullException.ThrowIfNull(tables);

        PackId = packId;
        FormatVersion = formatVersion;
        SourceUrl = sourceUrl;
        SourceArchiveId = sourceArchiveId;
        SourceSha256 = sourceSha256;
        ExtractorScript = extractorScript;
        LegendBasis = legendBasis;
        _tables = tables.ToArray();
    }

    public CpuPackId PackId { get; }

    public int FormatVersion { get; }

    public string SourceUrl { get; }

    public string SourceArchiveId { get; }

    public string SourceSha256 { get; }

    public string ExtractorScript { get; }

    public string LegendBasis { get; }

    public IReadOnlyList<InstructionClassificationTable> Tables => _tables;

    public int TotalCellCount
    {
        get
        {
            var total = 0;
            for (var i = 0; i < _tables.Length; i++)
            {
                total += _tables[i].Cells.Count;
            }

            return total;
        }
    }

    public int UndeterminedCellCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _tables.Length; i++)
            {
                var cells = _tables[i].Cells;
                for (var j = 0; j < cells.Count; j++)
                {
                    if (cells[j].Classification == InstructionExpansionKind.Undetermined)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }

    public InstructionClassificationTable? FindTable(string tableId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableId);

        for (var i = 0; i < _tables.Length; i++)
        {
            if (string.Equals(_tables[i].TableId, tableId, StringComparison.Ordinal))
            {
                return _tables[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves the classification and byte-sequence status for a (mnemonic, firstOperand, secondOperand) triple.
    /// </summary>
    public bool TryResolve(
        string mnemonic,
        string firstOperand,
        string secondOperand,
        out InstructionClassificationTable? table,
        out InstructionClassificationCell? cell,
        out InstructionExpansionKind classification,
        out ByteSequenceStatus byteSequenceStatus)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mnemonic);
        ArgumentException.ThrowIfNullOrWhiteSpace(firstOperand);
        ArgumentException.ThrowIfNullOrWhiteSpace(secondOperand);

        for (var i = 0; i < _tables.Length; i++)
        {
            var candidate = _tables[i];
            if (!candidate.AppliesToMnemonic(mnemonic))
            {
                continue;
            }

            if (candidate.TryGetCell(firstOperand, secondOperand, out var found) && found is not null)
            {
                var resolved = found.ResolveForMnemonic(mnemonic);
                table = candidate;
                cell = found;
                classification = resolved.Classification;
                byteSequenceStatus = resolved.ByteSequenceStatus;
                return true;
            }
        }

        table = null;
        cell = null;
        classification = InstructionExpansionKind.Undetermined;
        byteSequenceStatus = ByteSequenceStatus.Unresolved;
        return false;
    }

    /// <summary>
    /// Enumerates all expanded (mnemonic, table, cell, classification) entries whose
    /// byte sequence is explicitly <see cref="ByteSequenceStatus.PendingSynthesis"/>.
    /// </summary>
    public IEnumerable<(string Mnemonic, InstructionClassificationTable Table, InstructionClassificationCell Cell, InstructionExpansionKind Classification)> EnumeratePendingSynthesis()
    {
        for (var i = 0; i < _tables.Length; i++)
        {
            var table = _tables[i];
            for (var m = 0; m < table.Mnemonics.Count; m++)
            {
                var mnemonic = table.Mnemonics[m];
                for (var c = 0; c < table.Cells.Count; c++)
                {
                    var cell = table.Cells[c];
                    var resolved = cell.ResolveForMnemonic(mnemonic);
                    if (resolved.ByteSequenceStatus == ByteSequenceStatus.PendingSynthesis)
                    {
                        yield return (mnemonic, table, cell, resolved.Classification);
                    }
                }
            }
        }
    }
}
