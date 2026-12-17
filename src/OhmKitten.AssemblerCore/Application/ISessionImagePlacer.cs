using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Application port that converts a single assembled <see cref="SourceObject"/>
/// into one or more address-placed images (wired to the Linker at the composition root).
/// </summary>
public interface ISessionImagePlacer
{
    /// <summary>Places the assembled object into gap-free contiguous images.</summary>
    /// <param name="entrySource">Name of the entry source associated with <paramref name="sourceObject"/>.</param>
    /// <param name="sourceObject">The assembled source object to place.</param>
    /// <returns>Placed images in ascending address order, or a structured placement failure.</returns>
    Result<IReadOnlyList<PlacedImage>> Place(string entrySource, SourceObject sourceObject);
}
