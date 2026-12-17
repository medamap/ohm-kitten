using System.Buffers.Binary;
using System.Text;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Bounds-checked little-endian cursor over object format bytes.</summary>
internal ref struct ObjectFormatReader
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly ReadOnlySpan<byte> _data;
    private int _position;

    public ObjectFormatReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _position = 0;
    }

    public readonly int Position => _position;

    public readonly int Remaining => _data.Length - _position;

    public bool TryReadByte(out byte value)
    {
        if (Remaining < sizeof(byte))
        {
            value = 0;
            return false;
        }

        value = _data[_position];
        _position += sizeof(byte);
        return true;
    }

    public bool TryReadUInt16(out ushort value)
    {
        if (!TryReadSpan(sizeof(ushort), out var span))
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadUInt16LittleEndian(span);
        return true;
    }

    public bool TryReadUInt32(out uint value)
    {
        if (!TryReadSpan(sizeof(uint), out var span))
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadUInt32LittleEndian(span);
        return true;
    }

    public bool TryReadInt64(out long value)
    {
        if (!TryReadSpan(sizeof(long), out var span))
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadInt64LittleEndian(span);
        return true;
    }

    public bool TryReadBytes(int count, out ReadOnlySpan<byte> span) => TryReadSpan(count, out span);

    public bool TryReadLengthPrefixedBytes(out ReadOnlySpan<byte> span)
    {
        if (!TryReadUInt32(out var count) || count > Remaining)
        {
            span = default;
            return false;
        }

        return TryReadSpan((int)count, out span);
    }

    public static bool TryDecodeUtf8(ReadOnlySpan<byte> span, out string value)
    {
        try
        {
            value = StrictUtf8.GetString(span);
            return true;
        }
        catch (DecoderFallbackException)
        {
            value = string.Empty;
            return false;
        }
    }

    private bool TryReadSpan(int count, out ReadOnlySpan<byte> span)
    {
        if (count < 0 || count > Remaining)
        {
            span = default;
            return false;
        }

        span = _data.Slice(_position, count);
        _position += count;
        return true;
    }
}
