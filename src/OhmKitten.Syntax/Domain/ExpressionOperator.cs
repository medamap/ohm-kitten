namespace OhmKitten.Syntax.Domain;

public enum ExpressionOperatorArity
{
    Unary,
    Binary
}

/// <summary>Semantic families of expression operators, listed from loosest to tightest binding.</summary>
public enum ExpressionOperatorCategory
{
    Comparison,
    Bitwise,
    Shift,
    Additive,
    Multiplicative
}

/// <summary>
/// One known operator token with its arity, family, and precedence rank under
/// each Y-switch system. A greater rank binds tighter; ranks are only ordered
/// relative to each other within one system.
/// </summary>
public readonly struct ExpressionOperator : IEquatable<ExpressionOperator>
{
    private readonly string? _token;

    public ExpressionOperator(
        string token,
        ExpressionOperatorArity arity,
        ExpressionOperatorCategory category,
        int rankYOn,
        int rankYOff)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ArgumentException("An operator token must not be empty.", nameof(token));
        }

        if (arity is not ExpressionOperatorArity.Unary and not ExpressionOperatorArity.Binary)
        {
            throw new ArgumentOutOfRangeException(nameof(arity), "Unknown operator arity.");
        }

        if (!Enum.IsDefined(typeof(ExpressionOperatorCategory), category))
        {
            throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown operator category.");
        }

        if (rankYOn < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rankYOn), "A precedence rank must be positive.");
        }

        if (rankYOff < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rankYOff), "A precedence rank must be positive.");
        }

        _token = token;
        Arity = arity;
        Category = category;
        RankYOn = rankYOn;
        RankYOff = rankYOff;
    }

    /// <summary>Gets the exact source token; never normalized.</summary>
    public string Token => _token ?? string.Empty;

    public ExpressionOperatorArity Arity { get; }

    public ExpressionOperatorCategory Category { get; }

    /// <summary>Gets the rank when the Y switch is on: multiplicative above additive.</summary>
    public int RankYOn { get; }

    /// <summary>Gets the rank when the Y switch is off: all four arithmetic operators share one rank.</summary>
    public int RankYOff { get; }

    /// <summary>Returns false for the default struct value, which has no token.</summary>
    public bool IsValid => _token is not null;

    /// <summary>Selects the rank for the Y-switch value handed over by the session.</summary>
    public int GetRank(bool multiplicativePrecedence) => multiplicativePrecedence ? RankYOn : RankYOff;

    public bool Equals(ExpressionOperator other) =>
        string.Equals(_token, other._token, StringComparison.Ordinal)
        && Arity == other.Arity
        && Category == other.Category
        && RankYOn == other.RankYOn
        && RankYOff == other.RankYOff;

    public override bool Equals(object? obj) => obj is ExpressionOperator other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_token, Arity, Category, RankYOn, RankYOff);

    public static bool operator ==(ExpressionOperator left, ExpressionOperator right) => left.Equals(right);

    public static bool operator !=(ExpressionOperator left, ExpressionOperator right) => !left.Equals(right);
}
