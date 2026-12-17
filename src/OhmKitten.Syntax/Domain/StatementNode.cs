namespace OhmKitten.Syntax.Domain;

/// <summary>
/// One statement inside a logical line: the exact statement text with its
/// one-based starting column. The text keeps its inner spacing and is never
/// empty; the kind of the statement (mnemonic, pseudo-instruction, macro
/// call, $-command, structured keyword) is classified by later stages, not here.
/// </summary>
public sealed record StatementNode
{
    private StatementNode(string text, int column)
    {
        Text = text;
        Column = column;
    }

    /// <summary>The statement text with surrounding blanks removed and inner text exact.</summary>
    public string Text { get; }

    /// <summary>The one-based column of the first statement character in the original line.</summary>
    public int Column { get; }

    /// <summary>Returns false for a missing node; every constructed node is valid.</summary>
    public bool IsValid => !string.IsNullOrWhiteSpace(Text) && Column >= 1;

    /// <summary>Creates one statement node from already-trimmed text and its column.</summary>
    /// <param name="text">The statement text; must not be null, empty, or blank.</param>
    /// <param name="column">The one-based starting column; must be at least one.</param>
    public static StatementNode FromText(string text, int column)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("A statement requires non-blank text.", nameof(text));
        }

        if (column < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(column), "Statement columns are one-based.");
        }

        return new StatementNode(text, column);
    }
}
