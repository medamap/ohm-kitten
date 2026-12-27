using OhmKitten.Common.Domain;

namespace OhmKitten.Linker.Domain;

/// <summary>Links named source objects into placed images (§2.4).</summary>
public interface ILinker
{
    /// <summary>Preview local segment warnings before other link inputs are available.</summary>
    Error? PreviewSegmentUses(NamedSourceObject owner) => null;

    /// <summary>
    /// Places segments, matches EXTRN against PUBLIC symbols, finalizes
    /// fixups, and splits the result at address gaps.
    /// </summary>
    /// <param name="objects">Named source objects in input order.</param>
    /// <param name="request">Resolved link settings.</param>
    /// <returns>The placed output, or the first link failure as a structured error.</returns>
    Result<LinkedOutput> Link(IReadOnlyList<NamedSourceObject> objects, LinkRequest request);
}
