using OhmKitten.AssemblerCore.Domain;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>
/// S-OS .OBJ output: the 18-byte header followed by the image bytes verbatim.
/// The header carries the load address, the body size, and the entry address;
/// entry equals load until link metadata supplies a distinct entry point.
/// </summary>
internal sealed class SosObjFormat : IBinaryOutputFormat
{
    public string FormatId => "sos-obj";

    public byte[] Write(PlacedImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        var output = new byte[SosObjConstants.HeaderSize + image.Length];
        WriteUInt16(output, SosObjConstants.LoadAddressOffset, image.StartAddress.Value);
        WriteUInt32(output, SosObjConstants.BodySizeOffset, (uint)image.Length);
        WriteUInt16(output, SosObjConstants.EntryAddressOffset, image.StartAddress.Value);
        image.Bytes.Span.CopyTo(output.AsSpan(SosObjConstants.HeaderSize));
        return output;
    }

    private static void WriteUInt16(byte[] output, int offset, ushort value)
    {
        output[offset] = (byte)value;
        output[offset + 1] = (byte)(value >> 8);
    }

    private static void WriteUInt32(byte[] output, int offset, uint value)
    {
        output[offset] = (byte)value;
        output[offset + 1] = (byte)(value >> 8);
        output[offset + 2] = (byte)(value >> 16);
        output[offset + 3] = (byte)(value >> 24);
    }
}
