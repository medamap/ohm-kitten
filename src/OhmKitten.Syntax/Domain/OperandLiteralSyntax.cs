using System.Text;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The provisional string-literal reading rules for data operands, isolated
/// here because the canonical sources define no quoting rules: a literal
/// starts with a single or double quote, ends at the same quote, escapes by
/// doubling that quote, and treats the backslash as an ordinary character
/// (the same provisional rules the line parser scans with).
/// </summary>
public static class OperandLiteralSyntax
{
    public static bool IsQuote(char value) => value == '"' || value == '\'';

    /// <summary>
    /// Reads the quoted literal that starts at <paramref name="start"/> and
    /// reports where it ends and what it holds.
    /// </summary>
    /// <param name="text">The operand region being scanned; must not be null.</param>
    /// <param name="start">The index of the opening quote.</param>
    /// <param name="endExclusive">The index past the closing quote on success.</param>
    /// <param name="value">The unescaped inner content on success.</param>
    /// <returns>True with the end index and value, or false when unterminated.</returns>
    public static bool TryRead(string text, int start, out int endExclusive, out string value)
    {
        ArgumentNullException.ThrowIfNull(text);

        endExclusive = start;
        value = string.Empty;

        if (start < 0 || start >= text.Length || !IsQuote(text[start]))
        {
            return false;
        }

        var quote = text[start];
        var builder = new StringBuilder();
        var position = start + 1;
        while (position < text.Length)
        {
            var current = text[position];
            if (current == quote)
            {
                if (position + 1 < text.Length && text[position + 1] == quote)
                {
                    builder.Append(quote);
                    position += 2;
                    continue;
                }

                endExclusive = position + 1;
                value = builder.ToString();
                return true;
            }

            builder.Append(current);
            position++;
        }

        return false;
    }

    /// <summary>
    /// Validates one already-separated operand item as a string literal.
    /// </summary>
    /// <param name="itemText">The trimmed item text; must not be null.</param>
    /// <param name="value">The unescaped inner content on success.</param>
    /// <param name="detail">Why the item is not a well-formed literal on failure.</param>
    public static bool TryParseItem(string itemText, out string value, out string detail)
    {
        ArgumentNullException.ThrowIfNull(itemText);

        value = string.Empty;
        detail = string.Empty;

        if (itemText.Length == 0 || !IsQuote(itemText[0]))
        {
            detail = "a string literal must start with a quote.";
            return false;
        }

        if (!TryRead(itemText, 0, out var endExclusive, out value))
        {
            detail = "the string literal is unterminated.";
            return false;
        }

        if (endExclusive != itemText.Length)
        {
            value = string.Empty;
            detail = "unexpected text follows the closing quote.";
            return false;
        }

        return true;
    }
}
