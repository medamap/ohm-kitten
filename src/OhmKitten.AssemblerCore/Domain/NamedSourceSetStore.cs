namespace OhmKitten.AssemblerCore.Domain;

/// <summary>
/// An <see cref="ISourceStore"/> backed by a named source set: the
/// dictionary shape the public facade accepts (design §8.1). A single
/// in-memory string is the one-entry case, so this store covers both the
/// memory and named-set supply forms. Name matching is an exact ordinal
/// comparison (provisional; case and normalization rules for source names
/// are not in the design documents). The set is snapshotted at creation, so
/// later changes to the caller's dictionary cannot affect resolution, and the
/// store is safe to share between sessions once built.
/// </summary>
public sealed class NamedSourceSetStore : ISourceStore
{
    private readonly Dictionary<string, string> _sources;

    private NamedSourceSetStore(Dictionary<string, string> snapshot)
    {
        _sources = snapshot;
    }

    /// <summary>Creates one store from a named source set.</summary>
    /// <param name="sources">
    /// The source name to source text mapping; must not be null, and every
    /// key must be a non-blank name with non-null text.
    /// </param>
    public static NamedSourceSetStore FromDictionary(IReadOnlyDictionary<string, string> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        var snapshot = new Dictionary<string, string>(sources.Count, StringComparer.Ordinal);
        foreach (var entry in sources)
        {
            if (string.IsNullOrWhiteSpace(entry.Key))
            {
                throw new ArgumentException("A source name must not be blank.", nameof(sources));
            }

            if (entry.Value is null)
            {
                throw new ArgumentException(
                    $"The source '{entry.Key}' carries no text.",
                    nameof(sources));
            }

            snapshot.Add(entry.Key, entry.Value);
        }

        return new NamedSourceSetStore(snapshot);
    }

    /// <summary>Creates one store containing a single dynamically supplied source string.</summary>
    public static NamedSourceSetStore FromSingleSource(string name, string text)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A source name must not be blank.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(text);

        var snapshot = new Dictionary<string, string>(1, StringComparer.Ordinal)
        {
            [name] = text
        };
        return new NamedSourceSetStore(snapshot);
    }

    /// <inheritdoc />
    public bool TryGetSource(string name, out string? text)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
        {
            text = null;
            return false;
        }

        return _sources.TryGetValue(name, out text);
    }
}
