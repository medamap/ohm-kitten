using System.Buffers.Binary;
using System.Text;

namespace OhmKitten.Library.Infrastructure;

/// <summary>Little-endian byte sink for hand-written library format payloads.</summary>
internal sealed class LibraryFormatWriter
{
    private readonly List<byte> _bytes = new();

    public int Length => _bytes.Count;

    public void WriteUInt16(ushort value)
    {
        Span<byte> scratch = stackalloc byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16LittleEndian(scratch, value);
        _bytes.AddRange(scratch.ToArray());
    }

    public void WriteUInt32(uint value)
    {
        Span<byte> scratch = stackalloc byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(scratch, value);
        _bytes.AddRange(scratch.ToArray());
    }

    public void WriteBytes(ReadOnlySpan<byte> values)
    {
        foreach (var value in values)
        {
            _bytes.Add(value);
        }
    }

    public void WriteLengthPrefixedBytes(ReadOnlySpan<byte> values)
    {
        WriteUInt32((uint)values.Length);
        WriteBytes(values);
    }

    public void WriteString(string value) => WriteLengthPrefixedBytes(Encoding.UTF8.GetBytes(value));

    public byte[] ToArray() => _bytes.ToArray();
}
