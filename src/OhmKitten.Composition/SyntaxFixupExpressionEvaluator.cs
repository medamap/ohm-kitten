using OhmKitten.Linker.Domain;
using OhmKitten.Syntax.Application;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Linker fixup expression evaluator backed by Syntax's expression parser and
/// evaluator (OHM-0027 handoff: complex link-time fixup expressions).
/// </summary>
internal sealed class SyntaxFixupExpressionEvaluator : IFixupExpressionEvaluator
{
    private readonly IExpressionParser _parser;
    private readonly IExpressionEvaluator _evaluator;
    private readonly ExpressionParserOptions _parserOptions;

    public SyntaxFixupExpressionEvaluator(
        IExpressionParser parser,
        IExpressionEvaluator evaluator,
        bool multiplicativePrecedence = true,
        bool allowPercentLeadingSymbols = false)
    {
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(evaluator);

        _parser = parser;
        _evaluator = evaluator;
        _parserOptions = new ExpressionParserOptions(multiplicativePrecedence, allowPercentLeadingSymbols);
    }

    public bool TryEvaluate(string expressionText, IReadOnlyDictionary<string, long> symbols, out long value)
    {
        ArgumentNullException.ThrowIfNull(expressionText);
        ArgumentNullException.ThrowIfNull(symbols);

        value = 0;
        if (string.IsNullOrWhiteSpace(expressionText))
        {
            return false;
        }

        // Fast path for exact symbol name (preserves full 64-bit signed range when no operators appear)
        if (symbols.TryGetValue(expressionText.Trim(' ', '\t'), out var exact))
        {
            value = exact;
            return true;
        }

        var parsed = _parser.Parse(expressionText, _parserOptions);
        if (!parsed.Success || parsed.Node is null)
        {
            return false;
        }

        var resolver = new DictionarySymbolResolver(symbols);
        var eval = _evaluator.Evaluate(parsed.Node, new ExpressionEvaluationContext(0, resolver));
        if (!eval.IsResolved)
        {
            return false;
        }

        value = eval.Value;
        return true;
    }

    private sealed class DictionarySymbolResolver(IReadOnlyDictionary<string, long> symbols) : ISymbolResolver
    {
        public ExpressionValue ResolveSymbol(string name)
        {
            if (symbols.TryGetValue(name, out var raw) && raw >= 0 && raw <= uint.MaxValue)
            {
                return ExpressionValue.Resolved((uint)raw);
            }

            return ExpressionValue.Unresolved();
        }
    }
}
