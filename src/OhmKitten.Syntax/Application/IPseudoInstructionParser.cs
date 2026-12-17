using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>
/// Classifies one statement as a common pseudo-instruction and separates its
/// operand items. The caller supplies the effective C-switch value and
/// string-literal code page through <see cref="PseudoInstructionParserOptions"/>;
/// the parser never reads options state on its own (design §2.2).
/// </summary>
public interface IPseudoInstructionParser
{
    /// <summary>
    /// Parses one statement when its head token names a common
    /// pseudo-instruction. A matched mnemonic always yields a node; operand
    /// problems (empty items, malformed strings) travel as diagnostics in
    /// emission order. Statements of any other kind are left for later stages.
    /// </summary>
    /// <param name="statement">The statement to classify; must not be null.</param>
    /// <param name="sourceName">The owning source name; must not be blank.</param>
    /// <param name="lineNumber">The one-based line number.</param>
    /// <param name="options">The effective per-parse switch values.</param>
    /// <param name="result">The node plus its diagnostics on a match; null otherwise.</param>
    /// <returns>True when the statement is a common pseudo-instruction.</returns>
    bool TryParse(
        StatementNode statement,
        string sourceName,
        int lineNumber,
        PseudoInstructionParserOptions options,
        out PseudoInstructionParseResult? result);
}
