using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;

namespace OhmKitten.Library.Infrastructure;

/// <summary>Native OHML archive format: the first library-format sub-responsibility.</summary>
internal sealed class NativeLibraryFormat : ILibraryFormat
{
    private readonly ISourceObjectCodec _codec;

    public NativeLibraryFormat(ISourceObjectCodec codec)
    {
        ArgumentNullException.ThrowIfNull(codec);
        _codec = codec;
    }

    public Result<LibraryArchive> Read(ReadOnlySpan<byte> data) => NativeLibraryReader.Read(data, _codec);

    public byte[] Write(LibraryArchive archive) => NativeLibraryWriter.Write(archive, _codec);
}
