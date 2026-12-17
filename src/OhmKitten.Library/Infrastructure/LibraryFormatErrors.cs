using OhmKitten.Common.Domain;

namespace OhmKitten.Library.Infrastructure;

/// <summary>Structured failures for malformed native library files.</summary>
internal static class LibraryFormatErrors
{
    public static Error BadMagic() => new(
        "LIB_BAD_MAGIC",
        "The input is not a native library file (magic \"OHML\" missing).");

    public static Error Truncated() => new(
        "LIB_TRUNCATED",
        "The input ends before the declared structure is complete.");

    public static Error BadVersion(ushort version) => new(
        "LIB_BAD_VERSION",
        $"Unsupported library format version {version}.");

    public static Error BadFlags() => new(
        "LIB_BAD_FLAGS",
        "The header flags use reserved bits.");

    public static Error CrcMismatch() => new(
        "LIB_CRC_MISMATCH",
        "The trailing checksum does not match the file body.");

    public static Error DuplicateSection(ushort kind) => new(
        "LIB_DUPLICATE_SECTION",
        $"Section kind {kind} appears more than once.");

    public static Error MissingSection(string missing, string present) => new(
        "LIB_MISSING_SECTION",
        $"The archive has a {present} section but no {missing} section.");

    public static Error BadSectionLength(ushort kind) => new(
        "LIB_BAD_SECTION_LENGTH",
        $"Section kind {kind} declares a length its payload does not consume exactly.");

    public static Error BadString() => new(
        "LIB_BAD_STRING",
        "A length-prefixed field is not valid UTF-8.");

    public static Error BadValue(string detail) => new(
        "LIB_BAD_VALUE",
        $"A field value is outside its defined range: {detail}.");

    public static Error BadIndex() => new(
        "LIB_BAD_INDEX",
        "The stored symbol index does not match the decoded modules.");

    public static Error InvalidModel(string detail) => new(
        "LIB_INVALID_MODEL",
        $"The decoded content violates LibraryArchive invariants: {detail}.");
}
