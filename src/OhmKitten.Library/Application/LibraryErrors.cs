using OhmKitten.Common.Domain;

namespace OhmKitten.Library.Application;

/// <summary>Structured librarian failures (LIB_*).</summary>
internal static class LibraryErrors
{
    public static Error DuplicateModule(string moduleName) => new(
        "LIB_DUPLICATE_MODULE",
        $"Module '{moduleName}' is included more than once.");

    public static Error DuplicatePublic(string name) => new(
        "LIB_DUPLICATE_PUBLIC",
        $"The exported name '{name}' is defined by more than one module.");

    public static Error UnresolvedSymbol(string name) => new(
        "LIB_UNRESOLVED_SYMBOL",
        $"External symbol '{name}' has no exporting module in the archive.");
}
