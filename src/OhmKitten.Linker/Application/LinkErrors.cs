using OhmKitten.Common.Domain;

namespace OhmKitten.Linker.Application;

/// <summary>Structured link failures (LINK_*).</summary>
internal static class LinkErrors
{
    public static Error NoInput() => new(
        "LINK_NO_INPUT",
        "No source objects were supplied for linking.");

    public static Error DuplicateSource(string sourceName) => new(
        "LINK_DUPLICATE_SOURCE",
        $"Source '{sourceName}' is supplied more than once.");

    public static Error BadOrder(string detail) => new(
        "LINK_BAD_ORDER",
        $"The link order is invalid: {detail}.");

    public static Error NoBase(string sourceName) => new(
        "LINK_NO_BASE",
        $"Link mode b needs a numeric ORG in first source '{sourceName}', but it has none.");

    public static Error Conflict(string sourceName) => new(
        "LINK_CONFLICT",
        $"Link mode c cannot mix numeric ORG and ORG LABEL segments in source '{sourceName}'.");

    public static Error Overlap(string detail) => new(
        "LINK_OVERLAP",
        $"Placed segments overlap: {detail}.");

    public static Error AddressOverflow(string detail) => new(
        "LINK_ADDRESS_OVERFLOW",
        $"Placement exceeds the 16-bit address space: {detail}.");

    public static Error DuplicatePublic(string name) => new(
        "LINK_DUPLICATE_PUBLIC",
        $"The exported name '{name}' is defined more than once.");

    public static Error UnresolvedExtern(string name) => new(
        "LINK_UNRESOLVED_EXTRN",
        $"External symbol '{name}' has no matching PUBLIC definition.");

    public static Error UnresolvedFixup(string sourceName, string expressionText) => new(
        "LINK_UNRESOLVED_FIXUP",
        $"Source '{sourceName}' has a fixup the linker cannot resolve: '{expressionText}'.");

    public static Error FixupRange(string detail) => new(
        "LINK_FIXUP_RANGE",
        $"A fixup value does not fit its field: {detail}.");

    public static Error NoEntry(string detail) => new(
        "LINK_NO_ENTRY",
        $"Link mode d has no usable entry: {detail}.");
}
