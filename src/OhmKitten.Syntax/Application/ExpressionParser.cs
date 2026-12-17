using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class ExpressionParser : IExpressionParser
{
    private static readonly DiagnosticCode IllegalExpressionCode = CreateCode("OHM-SYN-004");
    private static readonly DiagnosticCode MissingDelimiterCode = CreateCode("OHM-SYN-005");

    public ExpressionParseResult Parse(
        string expressionText,
        ExpressionParserOptions options,
        SourceLocation? location = null)
    {
        ArgumentNullException.ThrowIfNull(expressionText);

        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A source location must be valid when supplied.", nameof(location));
        }

        if (ExpressionSyntax.TryParse(expressionText, options, out var node, out var error, out var detail))
        {
            return ExpressionParseResult.Succeeded(node!);
        }

        if (error == ExpressionSyntaxError.MissingClosingParenthesis)
        {
            return ExpressionParseResult.Failed([new Diagnostic(MissingDelimiterCode, location, detail)]);
        }

        return ExpressionParseResult.Failed([
            new Diagnostic(IllegalExpressionCode, location, string.Concat("Illegal expression: ", detail))
        ]);
    }

    private static DiagnosticCode CreateCode(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }
}
