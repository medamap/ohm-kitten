using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Separates one logical source line into its line-head symbol, statement
/// sequence, and comment. The caller supplies the effective M-switch value
/// through <see cref="LineParserOptions"/>; the parser never reads options
/// state on its own (design §2.2).
/// </summary>
public interface ILineParser
{
    /// <summary>
    /// Parses one logical line without line terminators. The result always
    /// carries a line node; line problems (overlong line, illegal symbol,
    /// multi-statement refusal) travel as diagnostics in emission order.
    /// </summary>
    /// <param name="text">The logical line text; must not be null, may be empty.</param>
    /// <param name="sourceName">The owning source name; must not be blank.</param>
    /// <param name="lineNumber">The one-based line number.</param>
    /// <param name="options">The effective per-parse switch values.</param>
    /// <returns>The line node plus its diagnostics; never null.</returns>
    LineParseResult Parse(string text, string sourceName, int lineNumber, LineParserOptions options);
}
