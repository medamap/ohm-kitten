using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Domain;

/// <summary>A source-object segment with bytes and placement intent.</summary>
public sealed class Segment
{
    public const int MaximumAddressSpaceSize = ushort.MaxValue + 1;

    private readonly byte[] _bytes;

    public Segment(SegmentId id, SegmentPlacement placement, ReadOnlySpan<byte> bytes)
    {
        if (!id.IsValid)
        {
            throw new ArgumentException("A valid segment identifier is required.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(placement);

        if (bytes.Length > MaximumAddressSpaceSize)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes), "A Z80 segment cannot exceed the 16-bit address space.");
        }

        if (placement.Kind == SegmentPlacementKind.Absolute
            && placement.StartAddress is { } startAddress
            && (long)startAddress.Value + bytes.Length > MaximumAddressSpaceSize)
        {
            throw new ArgumentException("The absolute segment extends beyond the Z80 address space.", nameof(bytes));
        }

        Id = id;
        Placement = placement;
        _bytes = bytes.ToArray();
    }

    public SegmentId Id { get; }

    public SegmentPlacement Placement { get; }

    public ReadOnlyMemory<byte> Bytes => _bytes;

    public int Length => _bytes.Length;

    public byte[] CopyBytes() => (byte[])_bytes.Clone();
}
