using System.Collections.ObjectModel;

namespace OhmKitten.Library.Domain;

/// <summary>An in-memory library archive: modules plus their derived symbol index.</summary>
/// <remarks>
/// Module names are unique within an archive (ordinal comparison), and no PUBLIC
/// symbol may be exported by more than one module, so the index maps each name
/// to exactly one module.
/// </remarks>
public sealed class LibraryArchive
{
    private readonly ReadOnlyCollection<LibraryModule> _modules;
    private readonly ReadOnlyDictionary<string, string> _index;

    public LibraryArchive(IEnumerable<LibraryModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        var moduleArray = modules.ToArray();
        if (moduleArray.Any(module => module is null))
        {
            throw new ArgumentException("Archive modules must not contain null items.", nameof(modules));
        }

        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in moduleArray)
        {
            if (!seenNames.Add(module.ModuleName))
            {
                throw new ArgumentException(
                    $"Module '{module.ModuleName}' is included more than once.", nameof(modules));
            }
        }

        var index = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var module in moduleArray)
        {
            foreach (var symbol in module.SourceObject.PublicSymbols)
            {
                if (index.ContainsKey(symbol.Name))
                {
                    throw new ArgumentException(
                        $"The exported name '{symbol.Name}' is defined by more than one module.",
                        nameof(modules));
                }

                index.Add(symbol.Name, module.ModuleName);
            }
        }

        _modules = Array.AsReadOnly(moduleArray);
        _index = new ReadOnlyDictionary<string, string>(index);
    }

    /// <summary>Member modules in model order.</summary>
    public IReadOnlyList<LibraryModule> Modules => _modules;

    /// <summary>PUBLIC symbol name to exporting module name, sorted by ordinal.</summary>
    public IReadOnlyDictionary<string, string> Index => _index;

    /// <summary>Finds the module exporting a PUBLIC symbol, if any.</summary>
    /// <param name="symbolName">The PUBLIC symbol name to look up.</param>
    /// <param name="module">The exporting module, or null when no module exports it.</param>
    /// <returns>True when a module exports the symbol.</returns>
    public bool TryFindModule(string symbolName, out LibraryModule? module)
    {
        ArgumentNullException.ThrowIfNull(symbolName);

        module = null;
        if (!_index.TryGetValue(symbolName, out var moduleName))
        {
            return false;
        }

        foreach (var candidate in _modules)
        {
            if (string.Equals(candidate.ModuleName, moduleName, StringComparison.Ordinal))
            {
                module = candidate;
                return true;
            }
        }

        return false;
    }
}
