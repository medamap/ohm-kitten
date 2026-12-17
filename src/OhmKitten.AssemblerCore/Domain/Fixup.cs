namespace OhmKitten.AssemblerCore.Domain;

public enum FixupWidth
{
    Bits8 = 8,
    Bits16 = 16
}

public enum FixupKind
{
    Absolute,
    Relative
}

/// <summary>A not-yet-resolved expression embedded in a segment.</summary>
public sealed class Fixup
{
    public Fixup(SegmentPosition position, FixupWidth width, FixupKind kind, string expressionText)
    {
        if (!position.IsValid)
        {
            throw new ArgumentException("A valid segment position is required.", nameof(position));
        }

        if (width is not FixupWidth.Bits8 and not FixupWidth.Bits16)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Fixup width must be 8 or 16 bits.");
        }

        if (kind is not FixupKind.Absolute and not FixupKind.Relative)
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (string.IsNullOrWhiteSpace(expressionText))
        {
            throw new ArgumentException("A fixup expression must not be empty.", nameof(expressionText));
        }

        Position = position;
        Width = width;
        Kind = kind;
        ExpressionText = expressionText;
    }

    public SegmentPosition Position { get; }

    public FixupWidth Width { get; }

    public FixupKind Kind { get; }

    public string ExpressionText { get; }

    public int WidthInBytes => Width == FixupWidth.Bits8 ? 1 : 2;
}
