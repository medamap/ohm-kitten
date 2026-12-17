namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Stable identifier of one CPU definition pack, such as "z80". The value is opaque pack data, never interpreted by the core.</summary>
public readonly struct CpuPackId : IEquatable<CpuPackId>, IComparable<CpuPackId>
{
    private readonly string? _value;

    public CpuPackId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A CPU pack identifier must not be empty.", nameof(value));
        }

        _value = value;
    }

    public string Value => _value ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_value);

    public int CompareTo(CpuPackId other) => string.Compare(_value, other._value, StringComparison.Ordinal);

    public bool Equals(CpuPackId other) => string.Equals(_value, other._value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is CpuPackId other && Equals(other);

    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => Value;

    public static bool operator ==(CpuPackId left, CpuPackId right) => left.Equals(right);

    public static bool operator !=(CpuPackId left, CpuPackId right) => !left.Equals(right);
}
