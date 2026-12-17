namespace OhmKitten.AssemblerCore.Domain;

/// <summary>
/// Port that supplies source text by name. File sources, in-memory strings,
/// and named source sets are unified behind this port (design §7.2), so
/// $INCLUDE and $CHAIN resolve the same way however the sources were given.
/// Implementations must be synchronous and deterministic: the same name
/// always yields the same text within one store (design §5.1/§5.2).
/// </summary>
public interface ISourceStore
{
    /// <summary>
    /// Looks up one source by name. Only an exact lookup is performed; the
    /// store never enumerates its contents, so lookup order cannot leak into
    /// results (design §5.2).
    /// </summary>
    /// <param name="name">The source name; must not be null.</param>
    /// <param name="text">The source text on a hit; null otherwise.</param>
    /// <returns>True when the store holds a source under that name.</returns>
    bool TryGetSource(string name, out string? text);
}
