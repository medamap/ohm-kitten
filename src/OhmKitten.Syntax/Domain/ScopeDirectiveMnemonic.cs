namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Matches statement head tokens against the PUBLIC/EXTRN directive names
/// with an ASCII-only case-insensitive comparison (design §5.1 forbids
/// culture-dependent casing; whether the K switch governs these names is
/// undefined, so matching accepts any ASCII case, as with the neighboring
/// mnemonic tables). The head spellings themselves are provisional: the
/// canonical documents attest PUBLIC and EXTRN without fixing their statement
/// shape, so only this table changes when the original-manual wording settles
/// it (for example a trailing-"::" label-public form instead of a head).
/// </summary>
public static class ScopeDirectiveMnemonic
{
    public static bool TryParseName(string? token, out ScopeDirectiveKind kind)
    {
        if (token is not null)
        {
            if (EqualsAsciiIgnoreCase(token, "PUBLIC"))
            {
                kind = ScopeDirectiveKind.Public;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "EXTRN"))
            {
                kind = ScopeDirectiveKind.Extern;
                return true;
            }
        }

        kind = default;
        return false;
    }

    public static string CanonicalName(ScopeDirectiveKind kind) => kind switch
    {
        ScopeDirectiveKind.Public => "PUBLIC",
        ScopeDirectiveKind.Extern => "EXTRN",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown scope-directive kind.")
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
