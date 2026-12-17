using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.Linker.Domain;

/// <summary>A link input: a source name paired with its source object.</summary>
public sealed class NamedSourceObject
{
    public NamedSourceObject(string sourceName, SourceObject sourceObject)
    {
        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A source name must not be empty.", nameof(sourceName));
        }

        ArgumentNullException.ThrowIfNull(sourceObject);

        SourceName = sourceName;
        SourceObject = sourceObject;
    }

    public string SourceName { get; }

    public SourceObject SourceObject { get; }
}
