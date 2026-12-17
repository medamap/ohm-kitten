namespace OhmKitten.AssemblerCore.Domain;

/// <summary>Stable identity for a segment within a source object.</summary>
public readonly struct SegmentId : IEquatable<SegmentId>, IComparable<SegmentId>
{
    private readonly string? _value;

    public SegmentId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A segment identifier must not be empty.", nameof(value));
        }

        _value = value;
    }

    public string Value => _value ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_value);

    public int CompareTo(SegmentId other) => string.Compare(_value, other._value, StringComparison.Ordinal);

    public bool Equals(SegmentId other) => string.Equals(_value, other._value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is SegmentId other && Equals(other);

    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => Value;

    public static bool operator ==(SegmentId left, SegmentId right) => left.Equals(right);

    public static bool operator !=(SegmentId left, SegmentId right) => !left.Equals(right);
}
