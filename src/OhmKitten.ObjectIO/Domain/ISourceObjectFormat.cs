using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.ObjectIO.Domain;

/// <summary>
/// Common contract for SourceObject persistence formats.
/// Each concrete object format is a swappable sub-responsibility behind this contract.
/// </summary>
public interface ISourceObjectFormat
{
    /// <summary>Reads a source object from its persisted byte representation.</summary>
    /// <param name="data">The complete persisted bytes of one source object.</param>
    /// <returns>The decoded source object, or a structured failure for malformed input.</returns>
    Result<SourceObject> Read(ReadOnlySpan<byte> data);

    /// <summary>Writes a source object to its persisted byte representation.</summary>
    /// <param name="sourceObject">The source object to persist.</param>
    /// <returns>Deterministic bytes: the same input always yields the same bytes.</returns>
    byte[] Write(SourceObject sourceObject);
}
