namespace OhmKitten.Options.Domain;

/// <summary>A deterministic text encoding identifier represented by its code page.</summary>
public readonly struct TextEncoding : IEquatable<TextEncoding>
{
    public TextEncoding(int codePage)
    {
        if (codePage <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(codePage), "A code page must be positive.");
        }

        CodePage = codePage;
    }

    public static TextEncoding Utf8 { get; } = new(65001);

    public static TextEncoding ShiftJis { get; } = new(932);

    public int CodePage { get; }

    public bool IsValid => CodePage > 0;

    public bool Equals(TextEncoding other) => CodePage == other.CodePage;

    public override bool Equals(object? obj) => obj is TextEncoding other && Equals(other);

    public override int GetHashCode() => CodePage;

    public override string ToString() => CodePage.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static bool operator ==(TextEncoding left, TextEncoding right) => left.Equals(right);

    public static bool operator !=(TextEncoding left, TextEncoding right) => !left.Equals(right);
}
