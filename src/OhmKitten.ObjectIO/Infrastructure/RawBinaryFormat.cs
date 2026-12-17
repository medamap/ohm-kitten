using OhmKitten.AssemblerCore.Domain;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Raw binary output: the placed image bytes verbatim, with no header.</summary>
internal sealed class RawBinaryFormat : IBinaryOutputFormat
{
    public string FormatId => "raw";

    public byte[] Write(PlacedImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        return image.CopyBytes();
    }
}
