namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Matches statement head tokens against the structured-statement frame with
/// an ASCII-only case-insensitive comparison (design §5.1 forbids
/// culture-dependent casing; whether the K switch governs these names is
/// undefined, so matching accepts any ASCII case, as with the neighboring
/// mnemonic tables). IF/WHILE/UNTIL/DO/EXIT, EF/ELSEIF, ELSE, FI/ENDIF, and
/// block delimiters <c>{</c>/<c>}</c> with substitute <c>[</c>/<c>]</c> are
/// Documented in the OHM-Z80 manual transcription (■構造化制御文; EF/FI
/// upgraded from provisional reconstructed-source-only to Documented in
/// OHM-0046).
/// </summary>
public static class StructuredMnemonic
{
    public static bool TryParseHead(string? head, out StructuredHead parsed)
    {
        if (head is not null)
        {
            if (EqualsAsciiIgnoreCase(head, "IF"))
            {
                parsed = StructuredHead.If;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "WHILE"))
            {
                parsed = StructuredHead.While;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "UNTIL"))
            {
                parsed = StructuredHead.Until;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "DO"))
            {
                parsed = StructuredHead.Do;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "EXIT"))
            {
                parsed = StructuredHead.Exit;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "EF") || EqualsAsciiIgnoreCase(head, "ELSEIF"))
            {
                parsed = StructuredHead.ElseIf;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "ELSE"))
            {
                parsed = StructuredHead.Else;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "FI") || EqualsAsciiIgnoreCase(head, "ENDIF"))
            {
                parsed = StructuredHead.EndIf;
                return true;
            }

            if (string.Equals(head, "{", StringComparison.Ordinal)
                || string.Equals(head, "[", StringComparison.Ordinal))
            {
                parsed = StructuredHead.OpenBrace;
                return true;
            }

            if (string.Equals(head, "}", StringComparison.Ordinal)
                || string.Equals(head, "]", StringComparison.Ordinal))
            {
                parsed = StructuredHead.CloseBrace;
                return true;
            }
        }

        parsed = default;
        return false;
    }

    public static string CanonicalName(StructuredHead head) => head switch
    {
        StructuredHead.If => "IF",
        StructuredHead.While => "WHILE",
        StructuredHead.Until => "UNTIL",
        StructuredHead.Do => "DO",
        StructuredHead.Exit => "EXIT",
        StructuredHead.ElseIf => "EF",
        StructuredHead.Else => "ELSE",
        StructuredHead.EndIf => "FI",
        StructuredHead.OpenBrace => "{",
        StructuredHead.CloseBrace => "}",
        _ => throw new ArgumentOutOfRangeException(nameof(head), head, "Unknown structured-statement head.")
    };

    private static bool EqualsAsciiIgnoreCase(string head, string upperName)
    {
        if (head.Length != upperName.Length)
        {
            return false;
        }

        for (var index = 0; index < head.Length; index++)
        {
            var current = head[index];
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
