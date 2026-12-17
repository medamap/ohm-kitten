namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The grammar outcome of one structured statement: its classified kind, the
/// exact head spelling, the parsed condition tree when the shape carries one,
/// and the raw operand region. Meaning (branch lowering, loop code, exit
/// context checks) belongs to the M3 lowering; this node records the shared
/// grammar only (design §2.1 R1).
/// </summary>
public sealed record StructuredStatementNode
{
    private StructuredStatementNode(
        StructuredStatementKind kind,
        string headSpelling,
        ExpressionNode? condition,
        string operandText)
    {
        Kind = kind;
        HeadSpelling = headSpelling;
        Condition = condition;
        OperandText = operandText;
    }

    /// <summary>Which classified shape this statement carries.</summary>
    public StructuredStatementKind Kind { get; }

    /// <summary>The head token exactly as written; never empty.</summary>
    public string HeadSpelling { get; }

    /// <summary>The parsed condition tree, or null when the shape carries none.</summary>
    public ExpressionNode? Condition { get; }

    /// <summary>The raw operand region after the head, trimmed; never null.</summary>
    public string OperandText { get; }

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid =>
        HeadSpelling is not null
        && HeadSpelling.Length != 0
        && OperandText is not null;

    /// <summary>Creates one structured-statement node from its already-separated parts.</summary>
    /// <param name="kind">The classified kind; must be defined.</param>
    /// <param name="headSpelling">The exact head token; must not be empty.</param>
    /// <param name="condition">The parsed condition tree, or null when the shape carries none.</param>
    /// <param name="operandText">The raw operand region; must not be null.</param>
    public static StructuredStatementNode FromParts(
        StructuredStatementKind kind,
        string headSpelling,
        ExpressionNode? condition,
        string operandText)
    {
        if (!Enum.IsDefined(typeof(StructuredStatementKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown structured-statement kind.");
        }

        if (headSpelling is null || headSpelling.Length == 0)
        {
            throw new ArgumentException("A structured statement requires a non-empty head spelling.", nameof(headSpelling));
        }

        ArgumentNullException.ThrowIfNull(operandText);

        return new StructuredStatementNode(kind, headSpelling, condition, operandText);
    }
}
