using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.Library.Domain;

/// <summary>Common contract for library archive formats (§7.3).</summary>
/// <remarks>
/// Each concrete library format is a swappable sub-responsibility behind this
/// contract. Member bytes are opaque to the format: an <see cref="ISourceObjectCodec"/>
/// encodes and decodes them, so this assembly never names a sibling responsibility.
/// </remarks>
public interface ILibraryFormat
{
    /// <summary>Reads a library archive from its persisted byte representation.</summary>
    /// <param name="data">The complete persisted bytes of one archive.</param>
    /// <returns>The decoded archive, or a structured failure for malformed input.</returns>
    Result<LibraryArchive> Read(ReadOnlySpan<byte> data);

    /// <summary>Writes a library archive to its persisted byte representation.</summary>
    /// <param name="archive">The archive to persist.</param>
    /// <returns>Deterministic bytes: the same input always yields the same bytes.</returns>
    byte[] Write(LibraryArchive archive);
}
