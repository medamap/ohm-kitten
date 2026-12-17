using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Domain;

/// <summary>
/// One contiguous placed binary image: a start address plus its finalized bytes.
/// The linker produces these (one per split boundary); the output stage writes each
/// to its final form. Gaps between images are a link-time split decision, never
/// implicit fill, so a single image is always gap-free by construction.
/// </summary>
public sealed class PlacedImage
{
    public const int MaximumAddressSpaceSize = ushort.MaxValue + 1;

    private readonly byte[] _bytes;

    public PlacedImage(Address startAddress, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaximumAddressSpaceSize)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes), "A placed image cannot exceed the 16-bit address space.");
        }

        if ((long)startAddress.Value + bytes.Length > MaximumAddressSpaceSize)
        {
            throw new ArgumentException("The placed image extends beyond the Z80 address space.", nameof(bytes));
        }

        StartAddress = startAddress;
        _bytes = bytes.ToArray();
    }

    public Address StartAddress { get; }

    public ReadOnlyMemory<byte> Bytes => _bytes;

    public int Length => _bytes.Length;

    public byte[] CopyBytes() => (byte[])_bytes.Clone();
}
