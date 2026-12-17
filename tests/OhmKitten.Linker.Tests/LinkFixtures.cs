using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Linker.Application;
using OhmKitten.Linker.Domain;

namespace OhmKitten.Linker.Tests;

/// <summary>SourceObject construction helpers for linker tests.</summary>
internal static class LinkFixtures
{
    public static SourceObjectMetadata Metadata() => new("Z80", "OHM", "1.0", "test", "credits");

    public static Segment AbsSegment(string id, ushort address, params byte[] bytes) =>
        new(new SegmentId(id), SegmentPlacement.AtAddress(new Address(address)), bytes);

    public static Segment RelocSegment(string id, string group, string entry, int alignment, params byte[] bytes) =>
        new(new SegmentId(id), SegmentPlacement.Relocatable(group, entry, alignment), bytes);

    public static Segment UnassignedSegment(string id, params byte[] bytes) =>
        new(new SegmentId(id), SegmentPlacement.Unassigned, bytes);

    public static SourceObject Object(
        Segment[] segments,
        PublicSymbol[]? publics = null,
        ExternalReference[]? externs = null,
        Fixup[]? fixups = null) =>
        new(Metadata(), segments, publics, externs, fixups);

    public static SourceObject SingleAbs(ushort address, params byte[] bytes) =>
        Object(new[] { AbsSegment("code", address, bytes) });

    public static NamedSourceObject Named(string name, SourceObject obj) => new(name, obj);

    public static PublicSymbol PublicAt(string name, string segmentId, int offset) =>
        new(name, new SymbolValue.InSegment(new SegmentPosition(new SegmentId(segmentId), offset)));

    public static PublicSymbol PublicAbs(string name, long value) =>
        new(name, new SymbolValue.Absolute(value));

    public static ExternalReference Extern(string name, params SegmentPosition[] useSites) =>
        new(name, useSites);

    public static SegmentPosition At(string segmentId, int offset) =>
        new(new SegmentId(segmentId), offset);

    public static Fixup AbsFixup(string segmentId, int offset, string expression) =>
        new(At(segmentId, offset), FixupWidth.Bits16, FixupKind.Absolute, expression);

    public static Fixup Abs8Fixup(string segmentId, int offset, string expression) =>
        new(At(segmentId, offset), FixupWidth.Bits8, FixupKind.Absolute, expression);

    public static Fixup RelFixup(string segmentId, int offset, string expression) =>
        new(At(segmentId, offset), FixupWidth.Bits8, FixupKind.Relative, expression);

    public static Linker.Application.Linker DefaultLinker() => new(new SymbolNameFixupEvaluator());

    public static LinkRequest Request(
        LinkPlacementMode mode,
        string? first = null,
        string[]? order = null,
        string? entryLabel = null,
        Address? entryAddress = null) =>
        new(mode, first, order, entryLabel, entryAddress);
}
