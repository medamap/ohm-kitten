using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Classifies one statement as a $-command and preserves its head spelling
/// plus operand text. Matching is ASCII case-insensitive; no switch value
/// affects the frame, so the parser takes no options. Statements whose head
/// is not $-led are left for later stages.
/// </summary>
public interface IDollarCommandParser
{
    /// <summary>
    /// Parses one statement when its head token is $-led. A matched head
    /// always yields a node; statements of any other kind are left for later
    /// stages.
    /// </summary>
    /// <param name="statement">The statement to classify; must not be null.</param>
    /// <param name="sourceName">The owning source name; must not be blank.</param>
    /// <param name="lineNumber">The one-based line number.</param>
    /// <param name="result">The node plus its diagnostics on a match; null otherwise.</param>
    /// <returns>True when the statement is a $-command.</returns>
    bool TryParse(
        StatementNode statement,
        string sourceName,
        int lineNumber,
        out DollarCommandParseResult? result);
}
