using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;

namespace OhmKitten.Composition;

internal sealed class OhmLibraryOperations : IOhmLibraryOperations
{
    private readonly ILibrarian _librarian;
    private readonly ILibraryFormat _libraryFormat;

    public OhmLibraryOperations(ILibrarian librarian, ILibraryFormat libraryFormat)
    {
        ArgumentNullException.ThrowIfNull(librarian);
        ArgumentNullException.ThrowIfNull(libraryFormat);

        _librarian = librarian;
        _libraryFormat = libraryFormat;
    }

    public Result<LibraryArchive> Create(IReadOnlyList<LibraryModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        return _librarian.Create(modules);
    }

    public Result<LibraryArchive> Add(LibraryArchive archive, LibraryModule module)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(module);
        return _librarian.Add(archive, module);
    }

    public Result<LibraryArchive> Open(ReadOnlySpan<byte> data) => _librarian.Open(data);

    public byte[] Write(LibraryArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return _libraryFormat.Write(archive);
    }

    public Result<IReadOnlyList<LibraryModule>> Select(LibraryArchive archive, IReadOnlyList<string> externals)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(externals);
        return _librarian.Select(archive, externals);
    }
}
