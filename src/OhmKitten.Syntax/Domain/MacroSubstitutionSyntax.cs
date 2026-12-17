using System.Text;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The provisional macro substitution table. Ten positional parameters
/// (%1…%9, %0 as the tenth) substitute actuals; macro-local references
/// ("?n") rewrite through the caller-supplied rule (the Symbols port at
/// expansion time). Both scans are single-pass over the text: substituted
/// actuals are never re-scanned, so an actual holding "%1" stays literal.
/// Substitution covers line-head symbols and statement texts; comments
/// travel verbatim. Only this table changes when the original-manual wording
/// settles the open points.
/// </summary>
public static class MacroSubstitutionSyntax
{
    /// <summary>The count of positional parameters (%1…%9 plus %0).</summary>
    public const int MaxParameters = 10;

    /// <summary>
    /// Splits one macro-call operand region into actuals: comma-separated,
    /// quote-aware (both quote kinds, kept verbatim), each item trimmed of
    /// surrounding blanks. Empty items stay as empty strings; an empty region
    /// yields no actuals.
    /// </summary>
    /// <param name="operandText">The operand region; must not be null.</param>
    /// <returns>The actuals in source order; never null.</returns>
    public static IReadOnlyList<string> SplitActuals(string operandText)
    {
        ArgumentNullException.ThrowIfNull(operandText);

        var actuals = new List<string>();
        if (operandText.Length == 0)
        {
            return actuals;
        }

        var itemStart = 0;
        var quote = '\0';
        for (var position = 0; position < operandText.Length; position++)
        {
            var current = operandText[position];
            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (current == '"' || current == '\'')
            {
                quote = current;
                continue;
            }

            if (current == ',')
            {
                actuals.Add(TrimBlanks(operandText, itemStart, position));
                itemStart = position + 1;
            }
        }

        actuals.Add(TrimBlanks(operandText, itemStart, operandText.Length));
        return actuals;
    }

    /// <summary>
    /// Substitutes "%d" parameters with actuals in one left-to-right pass:
    /// "%" plus an ASCII digit takes the actual ("%%" yields a literal "%",
    /// "%" before anything else — or at the end — stays literal), and a
    /// missing actual substitutes the empty string.
    /// </summary>
    /// <param name="text">The body text; must not be null.</param>
    /// <param name="actuals">The actuals in parameter order; must not be null.</param>
    /// <returns>The substituted text; never null.</returns>
    public static string SubstituteParameters(string text, IReadOnlyList<string> actuals)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(actuals);

        if (text.Length == 0)
        {
            return text;
        }

        var output = new StringBuilder(text.Length);
        for (var position = 0; position < text.Length; position++)
        {
            var current = text[position];
            if (current != '%' || position + 1 >= text.Length)
            {
                output.Append(current);
                continue;
            }

            var next = text[position + 1];
            if (next == '%')
            {
                output.Append('%');
                position++;
                continue;
            }

            if (!TryParameterSlot(next, out var slot))
            {
                output.Append(current);
                continue;
            }

            position++;
            if (slot < actuals.Count)
            {
                output.Append(actuals[slot]);
            }
        }

        return output.ToString();
    }

    /// <summary>
    /// Rewrites "?d" local references through one caller-supplied rule in a
    /// single left-to-right pass; "?" before anything else — or at the end —
    /// stays literal, and rewritten text is never re-scanned.
    /// </summary>
    /// <param name="text">The body text; must not be null.</param>
    /// <param name="rewrite">The rewrite rule over one "?n" token; must not be null.</param>
    /// <returns>The rewritten text; never null.</returns>
    public static string SubstituteLocals(string text, Func<string, string> rewrite)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(rewrite);

        if (text.Length == 0)
        {
            return text;
        }

        var output = new StringBuilder(text.Length);
        for (var position = 0; position < text.Length; position++)
        {
            var current = text[position];
            if (current != '?' || position + 1 >= text.Length || !IsAsciiDigit(text[position + 1]))
            {
                output.Append(current);
                continue;
            }

            var token = text.Substring(position, 2);
            position++;
            var rewritten = rewrite(token);
            if (rewritten is null)
            {
                throw new InvalidOperationException("The local-rewrite rule must not return null.");
            }

            output.Append(rewritten);
        }

        return output.ToString();
    }

    private static bool TryParameterSlot(char digit, out int slot)
    {
        if (digit >= '1' && digit <= '9')
        {
            slot = digit - '1';
            return true;
        }

        if (digit == '0')
        {
            slot = MaxParameters - 1;
            return true;
        }

        slot = 0;
        return false;
    }

    private static string TrimBlanks(string text, int start, int end)
    {
        while (start < end && IsBlank(text[start]))
        {
            start++;
        }

        while (end > start && IsBlank(text[end - 1]))
        {
            end--;
        }

        return text.Substring(start, end - start);
    }

    private static bool IsBlank(char value) => value == ' ' || value == '\t';

    private static bool IsAsciiDigit(char value) => value >= '0' && value <= '9';
}
