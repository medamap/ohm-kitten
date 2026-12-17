namespace OhmKitten.Syntax.Domain;

/// <summary>
/// One classified structured statement pinned to its source position: the
/// grammar node plus the zero-based line and statement indexes into the
/// validated input list. The M3 lowering replays these occurrences to rebuild
/// the block structure without re-parsing statement text.
/// </summary>
public sealed record StructuredOccurrence
{
    private StructuredOccurrence(StructuredStatementNode node, int lineIndex, int statementIndex)
    {
        Node = node;
        LineIndex = lineIndex;
        StatementIndex = statementIndex;
    }

    /// <summary>The grammar node; never null.</summary>
    public StructuredStatementNode Node { get; }

    /// <summary>The zero-based index of the containing line in the validated input.</summary>
    public int LineIndex { get; }

    /// <summary>The zero-based index of the statement within its line.</summary>
    public int StatementIndex { get; }

    /// <summary>Returns false for a missing occurrence; every constructed one is valid.</summary>
    public bool IsValid =>
        Node is not null && Node.IsValid && LineIndex >= 0 && StatementIndex >= 0;

    /// <summary>Creates one occurrence from its node and indexes.</summary>
    /// <param name="node">The grammar node; must not be null.</param>
    /// <param name="lineIndex">The zero-based line index; must be at least zero.</param>
    /// <param name="statementIndex">The zero-based statement index; must be at least zero.</param>
    public static StructuredOccurrence FromParts(StructuredStatementNode node, int lineIndex, int statementIndex)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (lineIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lineIndex), "Occurrence indexes are zero-based.");
        }

        if (statementIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(statementIndex), "Occurrence indexes are zero-based.");
        }

        return new StructuredOccurrence(node, lineIndex, statementIndex);
    }
}
