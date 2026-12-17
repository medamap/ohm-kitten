namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Per-parse switch values owned by the caller. This mirrors the M switch
/// (AssembleOptions.AllowMultiStatement) and % switch
/// (AssembleOptions.AllowPercentLeadingSymbols) as plain values so the Syntax
/// assembly never references the Options assembly; the session maps the
/// effective switch values into this struct before parsing each line.
/// </summary>
public readonly struct LineParserOptions : IEquatable<LineParserOptions>
{
    /// <summary>Creates parser options with an explicit multi-statement choice.</summary>
    /// <param name="allowMultiStatement">
    /// True when colon-separated multi-statement lines are accepted; false
    /// makes a second statement a Multi S. error diagnostic.
    /// </param>
    public LineParserOptions(bool allowMultiStatement)
        : this(allowMultiStatement, allowPercentLeadingSymbols: false)
    {
    }

    /// <summary>Creates parser options with explicit multi-statement and % switch choices.</summary>
    /// <param name="allowMultiStatement">
    /// True when colon-separated multi-statement lines are accepted; false
    /// makes a second statement a Multi S. error diagnostic.
    /// </param>
    /// <param name="allowPercentLeadingSymbols">
    /// True when the % switch is ON, allowing symbols to begin with '%'.
    /// </param>
    public LineParserOptions(bool allowMultiStatement, bool allowPercentLeadingSymbols)
    {
        AllowMultiStatement = allowMultiStatement;
        AllowPercentLeadingSymbols = allowPercentLeadingSymbols;
    }

    /// <summary>Whether more than one statement may share one logical line.</summary>
    public bool AllowMultiStatement { get; }

    /// <summary>Whether symbols starting with '%' are accepted (% switch).</summary>
    public bool AllowPercentLeadingSymbols { get; }

    public bool Equals(LineParserOptions other) =>
        AllowMultiStatement == other.AllowMultiStatement
        && AllowPercentLeadingSymbols == other.AllowPercentLeadingSymbols;

    public override bool Equals(object? obj) => obj is LineParserOptions other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(AllowMultiStatement, AllowPercentLeadingSymbols);

    public static bool operator ==(LineParserOptions left, LineParserOptions right) => left.Equals(right);

    public static bool operator !=(LineParserOptions left, LineParserOptions right) => !left.Equals(right);
}
