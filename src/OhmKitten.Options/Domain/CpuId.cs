namespace OhmKitten.Options.Domain;

/// <summary>Stable identifier of a CPU implementation selected for an assembly session.</summary>
public readonly struct CpuId : IEquatable<CpuId>, IComparable<CpuId>
{
    private readonly string? _value;

    public CpuId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A CPU identifier must not be empty.", nameof(value));
        }

        _value = value;
    }

    public static CpuId Z80 { get; } = new("z80");

    public string Value => _value ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_value);

    public int CompareTo(CpuId other) => string.Compare(_value, other._value, StringComparison.Ordinal);

    public bool Equals(CpuId other) => string.Equals(_value, other._value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is CpuId other && Equals(other);

    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => Value;

    public static bool operator ==(CpuId left, CpuId right) => left.Equals(right);

    public static bool operator !=(CpuId left, CpuId right) => !left.Equals(right);
}
