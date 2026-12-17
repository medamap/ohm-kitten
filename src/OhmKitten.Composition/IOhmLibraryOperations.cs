using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Public library operations exposed on <see cref="OhmAssembler.Library"/>
/// (design v1.0 §8.1: Library.Create / Library.Add / Library.Open).
/// </summary>
public interface IOhmLibraryOperations
{
    /// <summary>Creates a new library archive from member modules.</summary>
    Result<LibraryArchive> Create(IReadOnlyList<LibraryModule> modules);

    /// <summary>Returns a new archive with <paramref name="module"/> added.</summary>
    Result<LibraryArchive> Add(LibraryArchive archive, LibraryModule module);

    /// <summary>Opens a library archive from persisted bytes.</summary>
    Result<LibraryArchive> Open(ReadOnlySpan<byte> data);

    /// <summary>Serializes a library archive to deterministic bytes using the configured format.</summary>
    byte[] Write(LibraryArchive archive);

    /// <summary>Selects transitively referenced modules for the given external symbols.</summary>
    Result<IReadOnlyList<LibraryModule>> Select(LibraryArchive archive, IReadOnlyList<string> externals);
}
