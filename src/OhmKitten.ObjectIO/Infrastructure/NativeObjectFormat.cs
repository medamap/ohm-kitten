using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Native OHMO file format: the first object-format sub-responsibility.</summary>
internal sealed class NativeObjectFormat : ISourceObjectFormat
{
    public Result<SourceObject> Read(ReadOnlySpan<byte> data) => NativeObjectReader.Read(data);

    public byte[] Write(SourceObject sourceObject) => NativeObjectWriter.Write(sourceObject);
}
