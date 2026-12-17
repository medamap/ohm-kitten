namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Address width, value width, and store order of one pack (design v1.0 §4.1 static definition, addendum §2.1).</summary>
public sealed class AddressModel : IEquatable<AddressModel>
{
    public AddressModel(int addressWidthBits, int valueWidthBits, PackEndianness endianness)
    {
        ArgumentNullException.ThrowIfNull(endianness);

        AddressWidthBits = addressWidthBits;
        ValueWidthBits = valueWidthBits;
        Endianness = endianness;
    }

    public int AddressWidthBits { get; }

    public int ValueWidthBits { get; }

    public PackEndianness Endianness { get; }

    public bool IsValid =>
        AddressWidthBits > 0
        && ValueWidthBits > 0
        && Endianness.IsValid;

    public bool Equals(AddressModel? other)
    {
        if (other is null)
        {
            return false;
        }

        return AddressWidthBits == other.AddressWidthBits
            && ValueWidthBits == other.ValueWidthBits
            && Endianness.Equals(other.Endianness);
    }

    public override bool Equals(object? obj) => obj is AddressModel other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(AddressWidthBits, ValueWidthBits, Endianness);

    public static bool operator ==(AddressModel? left, AddressModel? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(AddressModel? left, AddressModel? right) => !(left == right);
}
