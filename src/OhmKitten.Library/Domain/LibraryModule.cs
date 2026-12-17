using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.Library.Domain;

/// <summary>A library member: a module name paired with its source object.</summary>
public sealed class LibraryModule
{
    public LibraryModule(string moduleName, SourceObject sourceObject)
    {
        if (string.IsNullOrWhiteSpace(moduleName))
        {
            throw new ArgumentException("A module name must not be empty.", nameof(moduleName));
        }

        ArgumentNullException.ThrowIfNull(sourceObject);

        ModuleName = moduleName;
        SourceObject = sourceObject;
    }

    public string ModuleName { get; }

    public SourceObject SourceObject { get; }
}
