namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One named field composed into an encoding word (E1): name, bit width, bit offset from the word's least significant bit, and value source.</summary>
public sealed class EncodingField : IEquatable<EncodingField>
{
    private readonly string? _name;

    public EncodingField(string name, int bitWidth, int bitOffset, FieldValueSource source)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(source);

        _name = name;
        BitWidth = bitWidth;
        BitOffset = bitOffset;
        Source = source;
    }

    public string Name => _name ?? string.Empty;

    public int BitWidth { get; }

    public int BitOffset { get; }

    public FieldValueSource Source { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_name)
        && BitWidth > 0
        && BitOffset >= 0
        && Source.IsValid;

    public bool Equals(EncodingField? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_name, other._name, StringComparison.Ordinal)
            && BitWidth == other.BitWidth
            && BitOffset == other.BitOffset
            && Source.Equals(other.Source);
    }

    public override bool Equals(object? obj) => obj is EncodingField other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_name, BitWidth, BitOffset, Source);

    public static bool operator ==(EncodingField? left, EncodingField? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(EncodingField? left, EncodingField? right) => !(left == right);
}
