namespace OhmKitten.Linker.Domain;

/// <summary>Default link-time evaluator: a fixup expression must be one exact symbol name.</summary>
/// <remarks>
/// v1 resolves single-name references (the EXTRN⇔PUBLIC matching of §2.4);
/// compound link-time expressions need a Syntax-backed evaluator, which the
/// composition root can substitute for this default.
/// </remarks>
public sealed class SymbolNameFixupEvaluator : IFixupExpressionEvaluator
{
    public bool TryEvaluate(string expressionText, IReadOnlyDictionary<string, long> symbols, out long value)
    {
        ArgumentNullException.ThrowIfNull(expressionText);
        ArgumentNullException.ThrowIfNull(symbols);

        if (string.IsNullOrWhiteSpace(expressionText))
        {
            value = 0;
            return false;
        }

        // Deliberately not TryGetValue: the caller's dictionary comparer is
        // unknown, and matching must stay ordinal either way.
        foreach (var pair in symbols)
        {
            if (string.Equals(pair.Key, expressionText, StringComparison.Ordinal))
            {
                value = pair.Value;
                return true;
            }
        }

        value = 0;
        return false;
    }
}
