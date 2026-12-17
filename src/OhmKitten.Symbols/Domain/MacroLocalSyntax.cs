namespace OhmKitten.Symbols.Domain;

/// <summary>
/// The macro-local label spelling rule (design §2.2: the resolution rule
/// belongs to Symbols). The body spelling "?n" rewrites to "..n" at
/// expansion; the session reads a "..n" spelling on an expanded line back to
/// "?n" and pairs it with the innermost provenance frame to form the
/// <see cref="MacroLocalKey"/>. Only a single ASCII digit qualifies on both
/// sides (provisional: the design attests "?1…?0" and "..1" without fixing a
/// longer grammar); only this table changes when the original-manual wording
/// settles the open points.
/// </summary>
public static class MacroLocalSyntax
{
    /// <summary>Rewrites one written local name to its expanded spelling.</summary>
    /// <param name="localName">The written name ("?n"); never null.</param>
    /// <returns>The expanded spelling ("..n").</returns>
    public static string Rewrite(string localName)
    {
        ArgumentNullException.ThrowIfNull(localName);

        if (!IsWrittenLocal(localName))
        {
            throw new ArgumentException("A macro-local name is '?' followed by one ASCII digit.", nameof(localName));
        }

        return string.Concat("..", localName.Substring(1, 1));
    }

    /// <summary>Reads one expanded spelling back to its written local name.</summary>
    /// <param name="text">The expanded spelling to test; never null.</param>
    /// <param name="localName">The written name ("?n") when the text qualifies; otherwise empty.</param>
    /// <returns>True when the text is ".." followed by one ASCII digit.</returns>
    public static bool TryParseRewritten(string text, out string localName)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 3 && text[0] == '.' && text[1] == '.' && IsAsciiDigit(text[2]))
        {
            localName = string.Concat("?", text.Substring(2, 1));
            return true;
        }

        localName = string.Empty;
        return false;
    }

    private static bool IsWrittenLocal(string text) =>
        text.Length == 2 && text[0] == '?' && IsAsciiDigit(text[1]);

    private static bool IsAsciiDigit(char value) => value >= '0' && value <= '9';
}
