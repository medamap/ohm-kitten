using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Adapter connecting Library's <see cref="ISourceObjectCodec"/> port to
/// ObjectIO's <see cref="ISourceObjectFormat"/> without sibling references (OHM-0028 handoff).
/// </summary>
internal sealed class ObjectIOSourceObjectCodec : ISourceObjectCodec
{
    private readonly ISourceObjectFormat _format;

    public ObjectIOSourceObjectCodec(ISourceObjectFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        _format = format;
    }

    public Result<SourceObject> Decode(ReadOnlySpan<byte> data) => _format.Read(data);

    public byte[] Encode(SourceObject sourceObject)
    {
        ArgumentNullException.ThrowIfNull(sourceObject);
        return _format.Write(sourceObject);
    }
}
