namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Explicit multi-byte store order of one pack (addendum §2.1). Endianness is
/// never a single word: the schema carries the byte order inside a 16-bit word
/// plus the 16-bit word order for 32- and 64-bit values, so middle-endian store
/// orders are expressible without ambiguity. Slot numbers count from the least
/// significant unit (byte 0 and word 0 are the least significant), and each
/// order lists the slots first-stored to last-stored. Construction is lenient so
/// that invalid pack data stays representable for diagnosis; the pack loader
/// rejects orders where <see cref="IsValid"/> is false.
/// </summary>
public sealed class PackEndianness : IEquatable<PackEndianness>
{
    private readonly int[] _byteOrder16;
    private readonly int[] _wordOrder32;
    private readonly int[] _byteOrderInWord32;
    private readonly int[] _wordOrder64;
    private readonly int[] _byteOrderInWord64;

    public PackEndianness(
        IReadOnlyList<int> byteOrder16,
        IReadOnlyList<int> wordOrder32,
        IReadOnlyList<int> byteOrderInWord32,
        IReadOnlyList<int> wordOrder64,
        IReadOnlyList<int> byteOrderInWord64)
    {
        ArgumentNullException.ThrowIfNull(byteOrder16);
        ArgumentNullException.ThrowIfNull(wordOrder32);
        ArgumentNullException.ThrowIfNull(byteOrderInWord32);
        ArgumentNullException.ThrowIfNull(wordOrder64);
        ArgumentNullException.ThrowIfNull(byteOrderInWord64);

        _byteOrder16 = CopyOf(byteOrder16);
        _wordOrder32 = CopyOf(wordOrder32);
        _byteOrderInWord32 = CopyOf(byteOrderInWord32);
        _wordOrder64 = CopyOf(wordOrder64);
        _byteOrderInWord64 = CopyOf(byteOrderInWord64);
    }

    /// <summary>Least significant unit first at every width.</summary>
    public static PackEndianness LittleEndian { get; } = new(
        new[] { 0, 1 },
        new[] { 0, 1 },
        new[] { 0, 1 },
        new[] { 0, 1, 2, 3 },
        new[] { 0, 1 });

    /// <summary>Most significant unit first at every width.</summary>
    public static PackEndianness BigEndian { get; } = new(
        new[] { 1, 0 },
        new[] { 1, 0 },
        new[] { 1, 0 },
        new[] { 3, 2, 1, 0 },
        new[] { 1, 0 });

    public IReadOnlyList<int> ByteOrder16 => _byteOrder16;

    public IReadOnlyList<int> WordOrder32 => _wordOrder32;

    public IReadOnlyList<int> ByteOrderInWord32 => _byteOrderInWord32;

    public IReadOnlyList<int> WordOrder64 => _wordOrder64;

    public IReadOnlyList<int> ByteOrderInWord64 => _byteOrderInWord64;

    public bool IsValid =>
        IsPermutation(_byteOrder16, 2)
        && IsPermutation(_wordOrder32, 2)
        && IsPermutation(_byteOrderInWord32, 2)
        && IsPermutation(_wordOrder64, 4)
        && IsPermutation(_byteOrderInWord64, 2);

    /// <summary>
    /// Expands the 32-bit word order plus in-word byte order into the full
    /// first-stored to last-stored source byte sequence (byte 0 is least
    /// significant). The result is empty unless the 32-bit orders are valid.
    /// </summary>
    public IReadOnlyList<int> Expand32()
    {
        if (!IsPermutation(_wordOrder32, 2) || !IsPermutation(_byteOrderInWord32, 2))
        {
            return Array.Empty<int>();
        }

        var expanded = new int[4];
        for (var position = 0; position < 2; position++)
        {
            var word = _wordOrder32[position];
            for (var inner = 0; inner < 2; inner++)
            {
                expanded[position * 2 + inner] = word * 2 + _byteOrderInWord32[inner];
            }
        }

        return expanded;
    }

    /// <summary>
    /// Expands the 64-bit word order plus in-word byte order into the full
    /// first-stored to last-stored source byte sequence. The result is empty
    /// unless the 64-bit orders are valid.
    /// </summary>
    public IReadOnlyList<int> Expand64()
    {
        if (!IsPermutation(_wordOrder64, 4) || !IsPermutation(_byteOrderInWord64, 2))
        {
            return Array.Empty<int>();
        }

        var expanded = new int[8];
        for (var position = 0; position < 4; position++)
        {
            var word = _wordOrder64[position];
            for (var inner = 0; inner < 2; inner++)
            {
                expanded[position * 2 + inner] = word * 2 + _byteOrderInWord64[inner];
            }
        }

        return expanded;
    }

    public bool Equals(PackEndianness? other)
    {
        if (other is null)
        {
            return false;
        }

        return SequenceEqual(_byteOrder16, other._byteOrder16)
            && SequenceEqual(_wordOrder32, other._wordOrder32)
            && SequenceEqual(_byteOrderInWord32, other._byteOrderInWord32)
            && SequenceEqual(_wordOrder64, other._wordOrder64)
            && SequenceEqual(_byteOrderInWord64, other._byteOrderInWord64);
    }

    public override bool Equals(object? obj) => obj is PackEndianness other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        AddSequence(ref hash, _byteOrder16);
        AddSequence(ref hash, _wordOrder32);
        AddSequence(ref hash, _byteOrderInWord32);
        AddSequence(ref hash, _wordOrder64);
        AddSequence(ref hash, _byteOrderInWord64);
        return hash.ToHashCode();
    }

    public static bool operator ==(PackEndianness? left, PackEndianness? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(PackEndianness? left, PackEndianness? right) => !(left == right);

    private static int[] CopyOf(IReadOnlyList<int> source)
    {
        var copy = new int[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

    private static bool IsPermutation(IReadOnlyList<int> order, int width)
    {
        if (order.Count != width)
        {
            return false;
        }

        var seen = new bool[width];
        for (var index = 0; index < order.Count; index++)
        {
            var slot = order[index];
            if (slot < 0 || slot >= width || seen[slot])
            {
                return false;
            }

            seen[slot] = true;
        }

        return true;
    }

    private static bool SequenceEqual(IReadOnlyList<int> left, IReadOnlyList<int> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (left[index] != right[index])
            {
                return false;
            }
        }

        return true;
    }

    private static void AddSequence(ref HashCode hash, IReadOnlyList<int> sequence)
    {
        for (var index = 0; index < sequence.Count; index++)
        {
            hash.Add(sequence[index]);
        }
    }
}
