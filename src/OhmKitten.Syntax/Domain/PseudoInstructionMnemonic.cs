namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Matches statement head tokens against the common pseudo-instruction
/// names with an ASCII-only case-insensitive comparison (design §5.1 forbids
/// culture-dependent casing; the K switch speaks of mnemonics only, so whether
/// it governs these names stays an open point and matching accepts any ASCII case).
/// </summary>
public static class PseudoInstructionMnemonic
{
    public static bool TryParseName(string? token, out PseudoInstructionKind kind)
    {
        if (token is not null)
        {
            if (EqualsAsciiIgnoreCase(token, "NAMESPACE"))
            {
                kind = PseudoInstructionKind.Namespace;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "ORG"))
            {
                kind = PseudoInstructionKind.Org;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "OFFSET"))
            {
                kind = PseudoInstructionKind.Offset;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "DB"))
            {
                kind = PseudoInstructionKind.Db;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "DM"))
            {
                kind = PseudoInstructionKind.Dm;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "DW"))
            {
                kind = PseudoInstructionKind.Dw;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "DS"))
            {
                kind = PseudoInstructionKind.Ds;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "EQU"))
            {
                kind = PseudoInstructionKind.Equ;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "ASET"))
            {
                kind = PseudoInstructionKind.Aset;
                return true;
            }

            if (EqualsAsciiIgnoreCase(token, "END"))
            {
                kind = PseudoInstructionKind.End;
                return true;
            }
        }

        kind = default;
        return false;
    }

    public static string CanonicalName(PseudoInstructionKind kind) => kind switch
    {
        PseudoInstructionKind.Namespace => "NAMESPACE",
        PseudoInstructionKind.Org => "ORG",
        PseudoInstructionKind.Offset => "OFFSET",
        PseudoInstructionKind.Db => "DB",
        PseudoInstructionKind.Dm => "DM",
        PseudoInstructionKind.Dw => "DW",
        PseudoInstructionKind.Ds => "DS",
        PseudoInstructionKind.Equ => "EQU",
        PseudoInstructionKind.Aset => "ASET",
        PseudoInstructionKind.End => "END",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown pseudo-instruction kind.")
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
