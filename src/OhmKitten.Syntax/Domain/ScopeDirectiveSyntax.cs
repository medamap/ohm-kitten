namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Provisional PUBLIC/EXTRN operand-list shape. The canonical documents fix
/// no list grammar, so this table isolates one reading: names separated by
/// commas, trimmed of surrounding trivia, with no quote awareness (a quote
/// character is ordinary text here, unlike data-operand lists). Only this
/// table changes when the original-manual wording settles the shape.
/// </summary>
public static class ScopeDirectiveSyntax
{
    /// <summary>The provisional separator between linkage names.</summary>
    public const char NameSeparator = ',';

    /// <summary>Checks one character for operand-list trivia.</summary>
    /// <param name="value">The character to check.</param>
    /// <returns>True for blank, tab, or line-break characters.</returns>
    public static bool IsTrivia(char value) => value == ' ' || value == '\t' || value == '\r' || value == '\n';
}
