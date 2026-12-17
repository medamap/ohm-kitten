namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Identifier of one instruction subset declared or referenced by a pack (addendum §2.5, E9). The value is opaque pack data.</summary>
public readonly struct CpuSubsetId : IEquatable<CpuSubsetId>, IComparable<CpuSubsetId>
{
    private readonly string? _value;

    public CpuSubsetId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A CPU subset identifier must not be empty.", nameof(value));
        }

        _value = value;
    }

    public string Value => _value ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_value);

    public int CompareTo(CpuSubsetId other) => string.Compare(_value, other._value, StringComparison.Ordinal);

    public bool Equals(CpuSubsetId other) => string.Equals(_value, other._value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is CpuSubsetId other && Equals(other);

    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => Value;

    public static bool operator ==(CpuSubsetId left, CpuSubsetId right) => left.Equals(right);

    public static bool operator !=(CpuSubsetId left, CpuSubsetId right) => !left.Equals(right);
}
