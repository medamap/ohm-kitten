namespace OhmKitten.Common.Domain;

/// <summary>A Z80 address in the 16-bit address space.</summary>
public readonly struct Address : IEquatable<Address>, IComparable<Address>
{
    public const ushort MaximumValue = ushort.MaxValue;

    public Address(ushort value)
    {
        Value = value;
    }

    public ushort Value { get; }

    public static bool TryCreate(int value, out Address address)
    {
        if (value < ushort.MinValue || value > MaximumValue)
        {
            address = default;
            return false;
        }

        address = new Address((ushort)value);
        return true;
    }

    public bool TryAdd(int offset, out Address address)
    {
        var value = (long)Value + offset;
        if (value < ushort.MinValue || value > MaximumValue)
        {
            address = default;
            return false;
        }

        address = new Address((ushort)value);
        return true;
    }

    public int CompareTo(Address other) => Value.CompareTo(other.Value);

    public bool Equals(Address other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is Address other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(Address left, Address right) => left.Equals(right);

    public static bool operator !=(Address left, Address right) => !left.Equals(right);
}
