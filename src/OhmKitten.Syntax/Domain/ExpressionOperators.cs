namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The default expression operator table: token spellings with their arity,
/// family, and precedence rank under each Y-switch system. The evaluator and
/// the future expression parser share this table as the single source of
/// truth for which operators are known.
/// </summary>
public static class ExpressionOperators
{
    private static readonly ExpressionOperator[] Operators =
    [
        new("+", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Additive, 4, 4),
        new("-", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Additive, 4, 4),
        new("*", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Multiplicative, 5, 4),
        new("/", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Multiplicative, 5, 4),
        new("=", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison, 1, 1),
        new("<>", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison, 1, 1),
        new("<", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison, 1, 1),
        new(">", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison, 1, 1),
        new("<=", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison, 1, 1),
        new(">=", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Comparison, 1, 1),
        new("&", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Bitwise, 2, 2),
        new("|", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Bitwise, 2, 2),
        new("^", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Bitwise, 2, 2),
        new("<<", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Shift, 3, 3),
        new(">>", ExpressionOperatorArity.Binary, ExpressionOperatorCategory.Shift, 3, 3),
        new("+", ExpressionOperatorArity.Unary, ExpressionOperatorCategory.Additive, 6, 6),
        new("-", ExpressionOperatorArity.Unary, ExpressionOperatorCategory.Additive, 6, 6),
        new("~", ExpressionOperatorArity.Unary, ExpressionOperatorCategory.Bitwise, 6, 6)
    ];

    /// <summary>Gets every known operator in a fixed, deterministic order.</summary>
    public static IReadOnlyList<ExpressionOperator> All => Operators;

    /// <summary>Finds the operator for an exact token and arity using ordinal comparison.</summary>
    public static bool TryFind(string? token, ExpressionOperatorArity arity, out ExpressionOperator found)
    {
        foreach (var candidate in Operators)
        {
            if (candidate.Arity == arity && string.Equals(candidate.Token, token, StringComparison.Ordinal))
            {
                found = candidate;
                return true;
            }
        }

        found = default;
        return false;
    }
}
