namespace OhmKitten.Syntax.Domain;

/// <summary>
/// Matches statement head tokens against the $-command frame with an
/// ASCII-only case-insensitive comparison (design §5.1 forbids
/// culture-dependent casing; whether the K switch governs these names is
/// undefined, so matching accepts any ASCII case, as with OHM-0010).
/// $INCLUDE/$CHAIN/$SW match exactly. The instruction names a $LIST family
/// without enumerating members, so any $LIST-led head joins the List kind
/// with its spelling preserved. Heads attested in the design documents but
/// interpreted by later tickets ($JMP/$JR/$JP/$PHASE/$HITKEY) stay Deferred;
/// other $-led heads stay Unknown.
/// $BEGIN/$END frame modules ($BEGIN carries its operand text opaquely; the
/// operand shape is unsettled) and pair up in the Symbols tracker.
/// $IF/$IF1/$IF2/$ELSE/$ENDIF frame conditional assembly ($IF carries its
/// operand text opaquely; the condition grammar is provisional) and pair up
/// in the conditional filter. $ELSE is attested only by its instruction, not
/// by the design documents, but promotion keeps every interpreted head out of
/// Unknown.
/// </summary>
public static class DollarCommandMnemonic
{
    public static bool TryParseHead(string? head, out DollarCommandKind kind)
    {
        if (head is not null && head.Length != 0 && head[0] == '$')
        {
            if (EqualsAsciiIgnoreCase(head, "$INCLUDE"))
            {
                kind = DollarCommandKind.Include;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$CHAIN"))
            {
                kind = DollarCommandKind.Chain;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$SW"))
            {
                kind = DollarCommandKind.Sw;
                return true;
            }

            if (StartsWithAsciiIgnoreCase(head, "$LIST"))
            {
                kind = DollarCommandKind.List;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$BEGIN"))
            {
                kind = DollarCommandKind.Begin;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$END"))
            {
                kind = DollarCommandKind.End;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$IF"))
            {
                kind = DollarCommandKind.If;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$IF1"))
            {
                kind = DollarCommandKind.If1;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$IF2"))
            {
                kind = DollarCommandKind.If2;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$ELSE"))
            {
                kind = DollarCommandKind.Else;
                return true;
            }

            if (EqualsAsciiIgnoreCase(head, "$ENDIF"))
            {
                kind = DollarCommandKind.Endif;
                return true;
            }

            if (IsDeferredHead(head))
            {
                kind = DollarCommandKind.Deferred;
                return true;
            }

            kind = DollarCommandKind.Unknown;
            return true;
        }

        kind = default;
        return false;
    }

    public static string CanonicalName(DollarCommandKind kind) => kind switch
    {
        DollarCommandKind.Include => "$INCLUDE",
        DollarCommandKind.Chain => "$CHAIN",
        DollarCommandKind.Sw => "$SW",
        DollarCommandKind.List => "$LIST",
        DollarCommandKind.Begin => "$BEGIN",
        DollarCommandKind.End => "$END",
        DollarCommandKind.If => "$IF",
        DollarCommandKind.If1 => "$IF1",
        DollarCommandKind.If2 => "$IF2",
        DollarCommandKind.Else => "$ELSE",
        DollarCommandKind.Endif => "$ENDIF",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Deferred and unknown $-commands keep only their written spelling.")
    };

    private static bool IsDeferredHead(string head) =>
        EqualsAsciiIgnoreCase(head, "$JMP")
        || EqualsAsciiIgnoreCase(head, "$JR")
        || EqualsAsciiIgnoreCase(head, "$JP")
        || EqualsAsciiIgnoreCase(head, "$PHASE")
        || EqualsAsciiIgnoreCase(head, "$HITKEY");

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

    private static bool StartsWithAsciiIgnoreCase(string head, string upperPrefix)
    {
        if (head.Length < upperPrefix.Length)
        {
            return false;
        }

        for (var index = 0; index < upperPrefix.Length; index++)
        {
            var current = head[index];
            if (current >= 'a' && current <= 'z')
            {
                current = (char)(current - ('a' - 'A'));
            }

            if (current != upperPrefix[index])
            {
                return false;
            }
        }

        return true;
    }
}
