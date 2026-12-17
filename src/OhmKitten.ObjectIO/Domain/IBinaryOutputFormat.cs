using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.ObjectIO.Domain;

/// <summary>
/// Common contract for final binary output formats.
/// Each concrete output format (raw binary, S-OS .OBJ, future formats such as
/// a.out) is a swappable sub-responsibility behind this contract; consumers
/// pick an implementation by <see cref="FormatId"/>.
/// </summary>
public interface IBinaryOutputFormat
{
    /// <summary>Stable format identifier used to select an implementation (for example "raw").</summary>
    string FormatId { get; }

    /// <summary>Writes one placed image to its final byte representation.</summary>
    /// <param name="image">The contiguous placed image to write.</param>
    /// <returns>Deterministic bytes: the same image always yields the same bytes.</returns>
    byte[] Write(PlacedImage image);
}
