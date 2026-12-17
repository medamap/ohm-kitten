using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Parses expression text into an <see cref="ExpressionNode"/> tree using
/// <see cref="ExpressionOperators"/> precedence (Y switch) and preserving
/// exact numeric literal spellings (design §5.4).
/// </summary>
public interface IExpressionParser
{
    /// <summary>Parses <paramref name="expressionText"/> into an AST node or diagnostics.</summary>
    ExpressionParseResult Parse(
        string expressionText,
        ExpressionParserOptions options,
        SourceLocation? location = null);
}
