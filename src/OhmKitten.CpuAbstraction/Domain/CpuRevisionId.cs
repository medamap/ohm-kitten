namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Identifier of one CPU revision an instruction definition applies to (instruction ticket item 5). The value is opaque pack data, such as a stepping or mask revision.</summary>
public readonly struct CpuRevisionId : IEquatable<CpuRevisionId>, IComparable<CpuRevisionId>
{
    private readonly string? _value;

    public CpuRevisionId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A CPU revision identifier must not be empty.", nameof(value));
        }

        _value = value;
    }

    public string Value => _value ?? string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(_value);

    public int CompareTo(CpuRevisionId other) => string.Compare(_value, other._value, StringComparison.Ordinal);

    public bool Equals(CpuRevisionId other) => string.Equals(_value, other._value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is CpuRevisionId other && Equals(other);

    public override int GetHashCode() => _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => Value;

    public static bool operator ==(CpuRevisionId left, CpuRevisionId right) => left.Equals(right);

    public static bool operator !=(CpuRevisionId left, CpuRevisionId right) => !left.Equals(right);
}
