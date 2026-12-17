namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The grammar outcome of one $-command statement: its frame kind, the exact
/// head spelling, and the operand region as written (trimmed of surrounding
/// trivia). Operand grammars are not in the design documents, so the text is
/// preserved opaquely; meaning (source resolution, switch changes, listing
/// control) belongs to the resolver and later stages (design §2.1 R1).
/// </summary>
public sealed record DollarCommandNode
{
    private DollarCommandNode(DollarCommandKind kind, string headSpelling, string operandText)
    {
        Kind = kind;
        HeadSpelling = headSpelling;
        OperandText = operandText;
    }

    /// <summary>Which frame slot this $-command occupies.</summary>
    public DollarCommandKind Kind { get; }

    /// <summary>The head token exactly as written, always $-led; never empty.</summary>
    public string HeadSpelling { get; }

    /// <summary>The operand region exactly as written, trimmed; never null, possibly empty.</summary>
    public string OperandText { get; }

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid =>
        HeadSpelling is not null
        && HeadSpelling.Length != 0
        && HeadSpelling[0] == '$'
        && OperandText is not null;

    /// <summary>Creates one $-command node from its already-separated parts.</summary>
    /// <param name="kind">The frame kind; must be defined.</param>
    /// <param name="headSpelling">The exact $-led head token; must not be empty.</param>
    /// <param name="operandText">The trimmed operand region; must not be null.</param>
    public static DollarCommandNode FromParts(
        DollarCommandKind kind,
        string headSpelling,
        string operandText)
    {
        if (!Enum.IsDefined(typeof(DollarCommandKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown $-command kind.");
        }

        if (headSpelling is null || headSpelling.Length == 0 || headSpelling[0] != '$')
        {
            throw new ArgumentException("A $-command requires a non-empty $-led head spelling.", nameof(headSpelling));
        }

        ArgumentNullException.ThrowIfNull(operandText);

        return new DollarCommandNode(kind, headSpelling, operandText);
    }
}
