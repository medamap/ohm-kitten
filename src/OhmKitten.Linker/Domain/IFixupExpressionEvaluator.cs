namespace OhmKitten.Linker.Domain;

/// <summary>Evaluates a fixup expression against the linked symbol table.</summary>
/// <remarks>
/// Implementations must be pure and deterministic: same expression and
/// symbols always yield the same value, with ordinal name matching and
/// culture-invariant number handling (§5.1, §5.2).
/// </remarks>
public interface IFixupExpressionEvaluator
{
    /// <summary>Symbol-only evaluators need only the direct lookup.</summary>
    ExpressionOrigin GetOrigin(string expression, IReadOnlyDictionary<string, long> symbols,
        Func<string, ExpressionOrigin> lookup) => lookup(expression.Trim());

    /// <summary>Tries to evaluate a link-time expression to an absolute value.</summary>
    /// <param name="expressionText">Fixup expression text (never null or empty).</param>
    /// <param name="symbols">Linked symbol values by exact name.</param>
    /// <param name="value">The evaluated value on success.</param>
    /// <returns>True when the expression resolved; false when it names unknown symbols or is malformed.</returns>
    bool TryEvaluate(string expressionText, IReadOnlyDictionary<string, long> symbols, out long value);
}
