using OhmKitten.Common.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Structured failures for malformed native object files.</summary>
internal static class ObjectFormatErrors
{
    public static Error BadMagic() => new(
        "OBJ_BAD_MAGIC",
        "The input is not a native object file (magic \"OHMO\" missing).");

    public static Error Truncated() => new(
        "OBJ_TRUNCATED",
        "The input ends before the declared structure is complete.");

    public static Error BadVersion(ushort version) => new(
        "OBJ_BAD_VERSION",
        $"Unsupported object format version {version}.");

    public static Error BadFlags() => new(
        "OBJ_BAD_FLAGS",
        "The header flags use reserved bits or disagree with the CREDIT section.");

    public static Error CrcMismatch() => new(
        "OBJ_CRC_MISMATCH",
        "The trailing checksum does not match the file body.");

    public static Error DuplicateSection(ushort kind) => new(
        "OBJ_DUPLICATE_SECTION",
        $"Section kind {kind} appears more than once.");

    public static Error BadSectionLength(ushort kind) => new(
        "OBJ_BAD_SECTION_LENGTH",
        $"Section kind {kind} declares a length its payload does not consume exactly.");

    public static Error BadString() => new(
        "OBJ_BAD_STRING",
        "A length-prefixed field is not valid UTF-8.");

    public static Error BadValue(string detail) => new(
        "OBJ_BAD_VALUE",
        $"A field value is outside its defined range: {detail}.");

    public static Error InvalidModel(string detail) => new(
        "OBJ_INVALID_MODEL",
        $"The decoded content violates SourceObject invariants: {detail}.");
}
