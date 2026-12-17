namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Effective per-parse switch values for <c>IExpressionParser</c>.
/// The caller supplies them explicitly so Syntax never reads Options state directly (design §2.2).
/// </summary>
public readonly struct ExpressionParserOptions : IEquatable<ExpressionParserOptions>
{
    public ExpressionParserOptions(bool multiplicativePrecedence, bool allowPercentLeadingSymbols)
    {
        MultiplicativePrecedence = multiplicativePrecedence;
        AllowPercentLeadingSymbols = allowPercentLeadingSymbols;
    }

    /// <summary>Switch Y: when true, * and / bind tighter than + and -; when false, all four share rank.</summary>
    public bool MultiplicativePrecedence { get; }

    /// <summary>Switch %: when true, '%' may start a symbol identifier instead of a binary literal.</summary>
    public bool AllowPercentLeadingSymbols { get; }

    public bool Equals(ExpressionParserOptions other) =>
        MultiplicativePrecedence == other.MultiplicativePrecedence
        && AllowPercentLeadingSymbols == other.AllowPercentLeadingSymbols;

    public override bool Equals(object? obj) => obj is ExpressionParserOptions other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(MultiplicativePrecedence, AllowPercentLeadingSymbols);

    public static bool operator ==(ExpressionParserOptions left, ExpressionParserOptions right) => left.Equals(right);

    public static bool operator !=(ExpressionParserOptions left, ExpressionParserOptions right) => !left.Equals(right);
}
