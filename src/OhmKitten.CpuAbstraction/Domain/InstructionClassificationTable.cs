namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One rectangular classification table extracted from a CPU reference manual appendix.
/// </summary>
public sealed class InstructionClassificationTable
{
    private readonly string[] _mnemonics;
    private readonly string[] _rowHeaders;
    private readonly string[] _colHeaders;
    private readonly InstructionClassificationCell[] _cells;
    private readonly Dictionary<(string First, string Second), InstructionClassificationCell> _cellLookup;

    public InstructionClassificationTable(
        string tableId,
        string sectionTitle,
        string subtitle,
        IReadOnlyList<string> mnemonics,
        int operandWidthBits,
        int htmlStartLine,
        int htmlEndLine,
        IReadOnlyList<string> rowHeaders,
        IReadOnlyList<string> colHeaders,
        IReadOnlyList<InstructionClassificationCell> cells,
        string? note = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(subtitle);
        ArgumentNullException.ThrowIfNull(mnemonics);
        ArgumentNullException.ThrowIfNull(rowHeaders);
        ArgumentNullException.ThrowIfNull(colHeaders);
        ArgumentNullException.ThrowIfNull(cells);

        TableId = tableId;
        SectionTitle = sectionTitle;
        Subtitle = subtitle;
        _mnemonics = mnemonics.ToArray();
        OperandWidthBits = operandWidthBits;
        HtmlStartLine = htmlStartLine;
        HtmlEndLine = htmlEndLine;
        _rowHeaders = rowHeaders.ToArray();
        _colHeaders = colHeaders.ToArray();
        _cells = cells.ToArray();
        Note = note;

        _cellLookup = new Dictionary<(string First, string Second), InstructionClassificationCell>(_cells.Length);
        for (var i = 0; i < _cells.Length; i++)
        {
            var c = _cells[i];
            _cellLookup[(c.FirstOperand, c.SecondOperand)] = c;
        }
    }

    public string TableId { get; }

    public string SectionTitle { get; }

    public string Subtitle { get; }

    public IReadOnlyList<string> Mnemonics => _mnemonics;

    public int OperandWidthBits { get; }

    public int HtmlStartLine { get; }

    public int HtmlEndLine { get; }

    public IReadOnlyList<string> RowHeaders => _rowHeaders;

    public IReadOnlyList<string> ColHeaders => _colHeaders;

    public string? Note { get; }

    public IReadOnlyList<InstructionClassificationCell> Cells => _cells;

    public bool AppliesToMnemonic(string mnemonic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mnemonic);

        for (var i = 0; i < _mnemonics.Length; i++)
        {
            if (string.Equals(_mnemonics[i], mnemonic, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetCell(string firstOperand, string secondOperand, out InstructionClassificationCell? cell)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstOperand);
        ArgumentException.ThrowIfNullOrWhiteSpace(secondOperand);

        return _cellLookup.TryGetValue((firstOperand, secondOperand), out cell);
    }
}
