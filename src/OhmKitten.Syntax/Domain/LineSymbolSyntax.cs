namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Canonical symbol spelling rules based on the manual's forbidden-set
/// definition (■シンボル):
/// (1) written from column 1 when defining a line-head symbol,
/// (2) first character is not '$', '%', '0'-'9', '"', or '\''
///     (leading '%' is allowed only when the % switch is ON),
/// (3) contains no whitespace, ':', ';', ',', '+', '-', '*', '/', '=', '&lt;', '&gt;', '(', or ')'.
/// Characters outside that forbidden set — including '[', ']', '#', '!', '@' —
/// are legal symbol characters. Scope-qualifier pairs ('::') are permitted
/// inside a symbol spelling as a multi-colon run.
/// </summary>
public static class LineSymbolSyntax
{
    /// <summary>
    /// Checks one symbol token against the forbidden-set spelling rules.
    /// This overload preserves legacy compatibility for existing callers that
    /// pass no switch state (permitting leading '$' and '%'); use
    /// <see cref="TryValidate(string, bool, out string)"/> for switch-aware
    /// strict validation.
    /// </summary>
    /// <param name="symbol">The extracted token; must not be null or empty.</param>
    /// <param name="detail">The violation detail for the diagnostic, or empty when valid.</param>
    /// <returns>True when the token passes the symbol spelling rules.</returns>
    public static bool TryValidate(string symbol, out string detail) =>
        TryValidateCore(symbol, allowPercentLeadingSymbols: true, allowDollarLeading: true, out detail);

    /// <summary>
    /// Checks one symbol token against the canonical forbidden-set spelling
    /// rules with explicit % switch state.
    /// </summary>
    /// <param name="symbol">The extracted token; must not be null or empty.</param>
    /// <param name="allowPercentLeadingSymbols">
    /// True when the % switch is ON (allowing symbols starting with '%');
    /// false rejects leading '%'.
    /// </param>
    /// <param name="detail">The violation detail for the diagnostic, or empty when valid.</param>
    /// <returns>True when the token passes the canonical symbol spelling rules.</returns>
    public static bool TryValidate(string symbol, bool allowPercentLeadingSymbols, out string detail) =>
        TryValidateCore(symbol, allowPercentLeadingSymbols, allowDollarLeading: false, out detail);

    /// <summary>
    /// Returns true if <paramref name="value"/> is in the canonical forbidden
    /// character set for symbol bodies (whitespace, ':', ';', ',', operators
    /// '+', '-', '*', '/', '=', '&lt;', '&gt;', '(', ')', or non-printable/non-ASCII).
    /// </summary>
    public static bool IsForbiddenBodyCharacter(char value) =>
        value < 0x21 || value > 0x7E
        || value == ':' || value == ';' || value == ','
        || value == '+' || value == '-' || value == '*' || value == '/'
        || value == '=' || value == '<' || value == '>'
        || value == '(' || value == ')';

    /// <summary>
    /// Returns true if <paramref name="value"/> is forbidden as the first
    /// character of a symbol under the given % switch setting.
    /// </summary>
    public static bool IsForbiddenHeadCharacter(char value, bool allowPercentLeadingSymbols) =>
        IsForbiddenBodyCharacter(value)
        || value == '$'
        || (value == '%' && !allowPercentLeadingSymbols)
        || (value >= '0' && value <= '9')
        || value == '"'
        || value == '\'';

    private static bool TryValidateCore(
        string symbol,
        bool allowPercentLeadingSymbols,
        bool allowDollarLeading,
        out string detail)
    {
        if (string.IsNullOrEmpty(symbol))
        {
            throw new ArgumentException("A symbol token must not be empty.", nameof(symbol));
        }

        var head = symbol[0];
        var forbiddenHead = allowDollarLeading
            ? (head != '$' && IsForbiddenHeadCharacter(head, allowPercentLeadingSymbols))
            : IsForbiddenHeadCharacter(head, allowPercentLeadingSymbols);
        if (forbiddenHead)
        {
            detail = $"The symbol '{symbol}' starts with '{head}'.";
            return false;
        }

        for (var index = 1; index < symbol.Length; index++)
        {
            var current = symbol[index];
            if (current == ':')
            {
                // Allow '::' scope qualifier runs inside a symbol (e.g. MOD::ENTRY),
                // but reject lone colons or trailing colons.
                if (index + 1 < symbol.Length && symbol[index + 1] == ':')
                {
                    while (index + 1 < symbol.Length && symbol[index + 1] == ':')
                    {
                        index++;
                    }

                    if (index == symbol.Length - 1)
                    {
                        detail = $"The symbol '{symbol}' holds ':'.";
                        return false;
                    }

                    continue;
                }

                detail = $"The symbol '{symbol}' holds ':'.";
                return false;
            }

            if (IsForbiddenBodyCharacter(current))
            {
                detail = $"The symbol '{symbol}' holds '{current}'.";
                return false;
            }
        }

        detail = string.Empty;
        return true;
    }
}
