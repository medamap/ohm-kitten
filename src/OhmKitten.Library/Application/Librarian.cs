using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;

namespace OhmKitten.Library.Application;

/// <summary>Builds archives, opens persisted bytes, and selects referenced modules.</summary>
/// <remarks>
/// Selection is a transitive fixpoint: each pulled module's own externals join
/// the queue, so the result closes over the archive. The pulled set guards
/// cycles, and the result keeps pull order for deterministic link input.
/// </remarks>
public sealed class Librarian : ILibrarian
{
    private readonly ILibraryFormat _format;

    public Librarian(ILibraryFormat format)
    {
        ArgumentNullException.ThrowIfNull(format);
        _format = format;
    }

    public Result<LibraryArchive> Create(IReadOnlyList<LibraryModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);

        if (modules.Any(module => module is null))
        {
            throw new ArgumentException("Archive modules must not contain null items.", nameof(modules));
        }

        var duplicateModule = FindDuplicateModule(modules);
        if (duplicateModule is not null)
        {
            return Result<LibraryArchive>.Failure(LibraryErrors.DuplicateModule(duplicateModule));
        }

        var duplicatePublic = FindDuplicatePublic(modules);
        if (duplicatePublic is not null)
        {
            return Result<LibraryArchive>.Failure(LibraryErrors.DuplicatePublic(duplicatePublic));
        }

        return Result<LibraryArchive>.Success(new LibraryArchive(modules));
    }

    public Result<LibraryArchive> Add(LibraryArchive archive, LibraryModule module)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(module);

        foreach (var existing in archive.Modules)
        {
            if (string.Equals(existing.ModuleName, module.ModuleName, StringComparison.Ordinal))
            {
                return Result<LibraryArchive>.Failure(LibraryErrors.DuplicateModule(module.ModuleName));
            }
        }

        foreach (var symbol in module.SourceObject.PublicSymbols)
        {
            if (archive.Index.ContainsKey(symbol.Name))
            {
                return Result<LibraryArchive>.Failure(LibraryErrors.DuplicatePublic(symbol.Name));
            }
        }

        var modules = new List<LibraryModule>(archive.Modules) { module };
        return Result<LibraryArchive>.Success(new LibraryArchive(modules));
    }

    public Result<LibraryArchive> Open(ReadOnlySpan<byte> data) => _format.Read(data);

    public Result<IReadOnlyList<LibraryModule>> Select(
        LibraryArchive archive,
        IReadOnlyList<string> externals)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(externals);

        if (externals.Any(name => name is null))
        {
            throw new ArgumentException("External names must not contain null items.", nameof(externals));
        }

        var pulled = new List<LibraryModule>();
        var pulledNames = new HashSet<string>(StringComparer.Ordinal);
        var queued = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();

        foreach (var seed in externals)
        {
            Enqueue(seed);
        }

        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            if (!archive.TryFindModule(name, out var module) || module is null)
            {
                return Result<IReadOnlyList<LibraryModule>>.Failure(
                    LibraryErrors.UnresolvedSymbol(name));
            }

            if (!pulledNames.Add(module.ModuleName))
            {
                continue;
            }

            pulled.Add(module);
            foreach (var external in module.SourceObject.ExternalReferences)
            {
                Enqueue(external.Name);
            }
        }

        return Result<IReadOnlyList<LibraryModule>>.Success(pulled);

        void Enqueue(string name)
        {
            if (queued.Add(name))
            {
                queue.Enqueue(name);
            }
        }
    }

    private static string? FindDuplicateModule(IReadOnlyList<LibraryModule> modules)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in modules)
        {
            if (!seen.Add(module.ModuleName))
            {
                return module.ModuleName;
            }
        }

        return null;
    }

    private static string? FindDuplicatePublic(IReadOnlyList<LibraryModule> modules)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in modules)
        {
            foreach (var symbol in module.SourceObject.PublicSymbols)
            {
                if (!seen.Add(symbol.Name))
                {
                    return symbol.Name;
                }
            }
        }

        return null;
    }
}
