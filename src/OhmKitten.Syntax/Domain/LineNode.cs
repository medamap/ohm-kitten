using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The parse outcome of one logical source line: an optional line-head
/// symbol, the statement sequence, an optional comment, the original line
/// position, and the exact input text. This is the ubiquitous-language
/// "line node" (design §10). Statements stay opaque text here; CPU and
/// pseudo-instruction parsers interpret them in later tickets.
/// </summary>
public sealed record LineNode
{
    private LineNode(
        string? symbol,
        IReadOnlyList<StatementNode> statements,
        string? comment,
        SourceLocation location,
        string originalText)
    {
        Symbol = symbol;
        Statements = statements;
        Comment = comment;
        Location = location;
        OriginalText = originalText;
    }

    /// <summary>The line-head symbol text, or null when the line defines none.</summary>
    public string? Symbol { get; }

    /// <summary>The statements on this line in source order; never null, possibly empty.</summary>
    public IReadOnlyList<StatementNode> Statements { get; }

    /// <summary>The comment text after the semicolon, verbatim, or null when absent.</summary>
    public string? Comment { get; }

    /// <summary>The position of this line (column one) in its named source.</summary>
    public SourceLocation Location { get; }

    /// <summary>The exact input line text, without line terminators.</summary>
    public string OriginalText { get; }

    public bool HasSymbol => Symbol is not null;

    public bool HasComment => Comment is not null;

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid =>
        Location.IsValid
        && OriginalText is not null
        && Statements is not null
        && (Symbol is null || Symbol.Length != 0);

    /// <summary>Creates one line node from its already-separated parts.</summary>
    /// <param name="symbol">The symbol text, or null; an empty string is rejected.</param>
    /// <param name="statements">The statements in source order; must not be null.</param>
    /// <param name="comment">The comment text, or null; emptiness is allowed (a bare semicolon).</param>
    /// <param name="location">The line position; must be valid.</param>
    /// <param name="originalText">The exact input line text; must not be null.</param>
    public static LineNode FromParts(
        string? symbol,
        IReadOnlyList<StatementNode> statements,
        string? comment,
        SourceLocation location,
        string originalText)
    {
        if (symbol is not null && symbol.Length == 0)
        {
            throw new ArgumentException("A line symbol must not be an empty string.", nameof(symbol));
        }

        ArgumentNullException.ThrowIfNull(statements);

        if (!location.IsValid)
        {
            throw new ArgumentException("A line node requires a valid source location.", nameof(location));
        }

        ArgumentNullException.ThrowIfNull(originalText);

        return new LineNode(symbol, statements, comment, location, originalText);
    }
}
