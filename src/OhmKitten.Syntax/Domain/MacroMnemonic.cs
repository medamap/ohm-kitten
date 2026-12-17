namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Matches statement head tokens against the four macro-directive names
/// with an ASCII-only case-insensitive comparison (design §5.1 forbids
/// culture-dependent casing; whether the K switch governs these names is
/// undefined, so matching accepts any ASCII case, as with OHM-0010).
/// </summary>
public static class MacroMnemonic
{
    public static bool TryParseDirective(string? token, out MacroDirectiveKind kind)
    {
        if (token is not null)
        {
            if (EqualsAsciiIgnoreCase(token, "MACRO"))
            {
                kind = MacroDirectiveKind.Macro;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "ENDM"))
            {
                kind = MacroDirectiveKind.Endm;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "REPT"))
            {
                kind = MacroDirectiveKind.Rept;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "EXITM"))
            {
                kind = MacroDirectiveKind.Exitm;
                return true;
            }
        }

        kind = default;
        return false;
    }

    public static string CanonicalName(MacroDirectiveKind kind) => kind switch
    {
        MacroDirectiveKind.Macro => "MACRO",
        MacroDirectiveKind.Endm => "ENDM",
        MacroDirectiveKind.Rept => "REPT",
        MacroDirectiveKind.Exitm => "EXITM",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown macro-directive kind.")
    };

    private static bool EqualsAsciiIgnoreCase(string token, string upperName)
    {
        if (token.Length != upperName.Length)
        {
            return false;
        }

        for (var index = 0; index < token.Length; index++)
        {
            var current = token[index];
            if (current >= 'a' && current <= 'z')
            {
                current = (char)(current - ('a' - 'A'));
            }

            if (current != upperName[index])
            {
                return false;
            }
        }

        return true;
    }
}
