using OhmKitten.Common.Domain;

namespace OhmKitten.Library.Domain;

/// <summary>Builds archives and supplies referenced modules (§2.1 R7, §8.1).</summary>
public interface ILibrarian
{
    /// <summary>Builds an archive from member modules.</summary>
    /// <param name="modules">Member modules in model order.</param>
    /// <returns>The built archive, or the first build failure as a structured error.</returns>
    Result<LibraryArchive> Create(IReadOnlyList<LibraryModule> modules);

    /// <summary>Adds one module to an archive.</summary>
    /// <param name="archive">The archive to extend.</param>
    /// <param name="module">The module to add.</param>
    /// <returns>The extended archive, or the first build failure as a structured error.</returns>
    Result<LibraryArchive> Add(LibraryArchive archive, LibraryModule module);

    /// <summary>Opens an archive from its persisted bytes.</summary>
    /// <param name="data">The complete persisted bytes of one archive.</param>
    /// <returns>The decoded archive, or a structured failure for malformed input.</returns>
    Result<LibraryArchive> Open(ReadOnlySpan<byte> data);

    /// <summary>Supplies only the modules that resolve the given externals.</summary>
    /// <param name="archive">The archive to select from.</param>
    /// <param name="externals">Unresolved external names seeding the selection.</param>
    /// <returns>
    /// The pulled modules in pull order (seed order, then each module's own
    /// externals), closed transitively over the archive.
    /// </returns>
    Result<IReadOnlyList<LibraryModule>> Select(
        LibraryArchive archive,
        IReadOnlyList<string> externals);
}
