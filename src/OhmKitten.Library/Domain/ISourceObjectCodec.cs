using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.Library.Domain;

/// <summary>Encodes and decodes the SourceObject bytes stored per archive member.</summary>
/// <remarks>
/// The port direction follows §2.2: sibling responsibilities never reference
/// each other, so the composition root supplies an adapter backed by the object
/// format (M5 wiring). A decode failure propagates unchanged; the member bytes
/// belong to the object format, so their diagnosis stays its own.
/// </remarks>
public interface ISourceObjectCodec
{
    /// <summary>Decodes one archive member's bytes into a source object.</summary>
    /// <param name="data">The member bytes stored in the archive.</param>
    /// <returns>The decoded source object, or the codec's structured failure.</returns>
    Result<SourceObject> Decode(ReadOnlySpan<byte> data);

    /// <summary>Encodes a source object into one archive member's bytes.</summary>
    /// <param name="sourceObject">The member's source object.</param>
    /// <returns>Deterministic bytes: the same input always yields the same bytes.</returns>
    byte[] Encode(SourceObject sourceObject);
}
