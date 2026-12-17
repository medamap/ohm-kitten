using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class SourceObjectTests
{
    private const string Credits = "原作者：大貫信昭（OHM-Z80）、監督：ぽっぽ、マネージャー：藤堂胡桃、実装担当：雪代 晶、ピック";

    [Fact]
    public void SourceObjectCarriesSegmentsSymbolsFixupsSourceMapAndMetadata()
    {
        var segmentId = new SegmentId("code");
        var position = new SegmentPosition(segmentId, 0);
        var segment = new Segment(
            segmentId,
            SegmentPlacement.Relocatable("FUNCTION", "START", 16),
            new byte[] { 0x00, 0x00 });
        var metadata = CreateMetadata();
        var symbol = new PublicSymbol("START", new SymbolValue.InSegment(position));
        var external = new ExternalReference("ROUTINE", new[] { position });
        var fixup = new Fixup(position, FixupWidth.Bits16, FixupKind.Absolute, "ROUTINE+2");
        var sourceMap = new SourceMapEntry(position, new SourceLocation("main.asm", 3, 1));

        var sourceObject = new SourceObject(
            metadata,
            new[] { segment },
            new[] { symbol },
            new[] { external },
            new[] { fixup },
            new[] { sourceMap });

        Assert.Same(metadata, sourceObject.Metadata);
        Assert.Same(segment, Assert.Single(sourceObject.Segments));
        Assert.Same(symbol, Assert.Single(sourceObject.PublicSymbols));
        Assert.Same(external, Assert.Single(sourceObject.ExternalReferences));
        Assert.Same(fixup, Assert.Single(sourceObject.Fixups));
        Assert.Same(sourceMap, Assert.Single(sourceObject.SourceMap));
        Assert.Equal("z80", sourceObject.Metadata.CpuId);
        Assert.Equal("ohm-z80", sourceObject.Metadata.DialectId);
        Assert.Equal("1.0", sourceObject.Metadata.DialectVersion);
        Assert.Equal("1.0.0", sourceObject.Metadata.GeneratorVersion);
        Assert.Equal(Credits, sourceObject.Metadata.Credits);
    }

    [Fact]
    public void SegmentCopiesInputBytesAndAbsolutePlacementCannotCrossAddressSpaceEnd()
    {
        var input = new byte[] { 0x12, 0x34 };
        var segment = new Segment(
            new SegmentId("code"),
            SegmentPlacement.AtAddress(new Address(0xFFFE)),
            input);

        input[0] = 0xFF;

        Assert.Equal(new byte[] { 0x12, 0x34 }, segment.Bytes.ToArray());
        Assert.Equal(2, segment.Length);
        Assert.Throws<ArgumentException>(() => new Segment(
            new SegmentId("overflow"),
            SegmentPlacement.AtAddress(new Address(0xFFFF)),
            new byte[] { 0x01, 0x02 }));
    }

    [Fact]
    public void SegmentPlacementRepresentsUnassignedAbsoluteAndRelocatableForms()
    {
        var absolute = SegmentPlacement.AtAddress(new Address(0x3000));
        var relocatable = SegmentPlacement.Relocatable("WORKGROUP", "WORK", 4);

        Assert.Equal(SegmentPlacementKind.Unassigned, SegmentPlacement.Unassigned.Kind);
        Assert.Equal(SegmentPlacementKind.Absolute, absolute.Kind);
        Assert.True(absolute.StartAddress.HasValue);
        Assert.Equal((ushort)0x3000, absolute.StartAddress.Value.Value);
        Assert.Equal(SegmentPlacementKind.Relocatable, relocatable.Kind);
        Assert.Equal("WORKGROUP", relocatable.GroupName);
        Assert.Equal("WORK", relocatable.EntryLabel);
        Assert.Equal(4, relocatable.Alignment);
    }

    [Theory]
    [InlineData("", "ENTRY", 1)]
    [InlineData("GROUP", " ", 1)]
    [InlineData("GROUP", "ENTRY", 0)]
    [InlineData("GROUP", "ENTRY", -1)]
    public void RelocatablePlacementRejectsMissingNamesOrInvalidAlignment(string group, string label, int alignment)
    {
        Assert.ThrowsAny<ArgumentException>(() => SegmentPlacement.Relocatable(group, label, alignment));
    }

    [Fact]
    public void SourceObjectCopiesCollectionsAndDefaultsOptionalCollectionsToEmpty()
    {
        var segments = new List<Segment> { CreateSegment() };
        var sourceObject = new SourceObject(CreateMetadata(), segments);

        segments.Clear();

        Assert.Single(sourceObject.Segments);
        Assert.Empty(sourceObject.PublicSymbols);
        Assert.Empty(sourceObject.ExternalReferences);
        Assert.Empty(sourceObject.Fixups);
        Assert.Empty(sourceObject.SourceMap);
        Assert.Throws<NotSupportedException>(() => ((IList<Segment>)sourceObject.Segments).Add(CreateSegment("other")));
    }

    [Fact]
    public void SourceObjectRejectsDuplicateSegmentIdentifiers()
    {
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { CreateSegment("code"), CreateSegment("code") }));
    }

    [Fact]
    public void PublicSymbolCanPointAtSegmentEndButNotBeyondIt()
    {
        var segment = CreateSegment("code", length: 2);
        var endLabel = new PublicSymbol("END", new SymbolValue.InSegment(new SegmentPosition(segment.Id, 2)));

        var sourceObject = new SourceObject(CreateMetadata(), new[] { segment }, new[] { endLabel });

        Assert.Same(endLabel, Assert.Single(sourceObject.PublicSymbols));
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            new[] { new PublicSymbol("OUTSIDE", new SymbolValue.InSegment(new SegmentPosition(segment.Id, 3))) }));
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            new[] { new PublicSymbol("MISSING", new SymbolValue.InSegment(new SegmentPosition(new SegmentId("other"), 0))) }));
    }

    [Fact]
    public void SourceObjectRejectsDuplicatePublicAndExternalNames()
    {
        var segment = CreateSegment();
        var duplicatePublics = new[]
        {
            new PublicSymbol("ENTRY", new SymbolValue.Absolute(1)),
            new PublicSymbol("ENTRY", new SymbolValue.Absolute(2))
        };
        var duplicateExternals = new[]
        {
            new ExternalReference("ROUTINE"),
            new ExternalReference("ROUTINE")
        };

        Assert.Throws<ArgumentException>(() => new SourceObject(CreateMetadata(), new[] { segment }, duplicatePublics));
        Assert.Throws<ArgumentException>(() => new SourceObject(CreateMetadata(), new[] { segment }, externalReferences: duplicateExternals));
    }

    [Fact]
    public void ExternalUseSitesMustReferToExistingBytes()
    {
        var segment = CreateSegment("code", length: 1);

        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            externalReferences: new[]
            {
                new ExternalReference("ROUTINE", new[] { new SegmentPosition(segment.Id, 1) })
            }));
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            externalReferences: new[]
            {
                new ExternalReference("ROUTINE", new[] { new SegmentPosition(new SegmentId("missing"), 0) })
            }));
    }

    [Fact]
    public void FixupAcceptsEightAndSixteenBitFormsAndRejectsOutOfBoundsFields()
    {
        var segment = CreateSegment("code", length: 2);
        var byteFixup = new Fixup(new SegmentPosition(segment.Id, 1), FixupWidth.Bits8, FixupKind.Relative, "TARGET-$-1");
        var wordFixup = new Fixup(new SegmentPosition(segment.Id, 0), FixupWidth.Bits16, FixupKind.Absolute, "TARGET");
        var sourceObject = new SourceObject(CreateMetadata(), new[] { segment }, fixups: new[] { byteFixup, wordFixup });

        Assert.Equal(2, sourceObject.Fixups.Count);
        Assert.Equal(1, byteFixup.WidthInBytes);
        Assert.Equal(2, wordFixup.WidthInBytes);
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            fixups: new[] { new Fixup(new SegmentPosition(segment.Id, 1), FixupWidth.Bits16, FixupKind.Absolute, "TARGET") }));
    }

    [Fact]
    public void FixupRejectsUnsupportedWidthKindAndEmptyExpression()
    {
        var position = new SegmentPosition(new SegmentId("code"), 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => new Fixup(position, (FixupWidth)24, FixupKind.Absolute, "TARGET"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Fixup(position, FixupWidth.Bits8, (FixupKind)7, "TARGET"));
        Assert.Throws<ArgumentException>(() => new Fixup(position, FixupWidth.Bits8, FixupKind.Absolute, " "));
    }

    [Fact]
    public void SourceMapRequiresUniquePositionsWithinExistingBytes()
    {
        var segment = CreateSegment("code", length: 2);
        var position = new SegmentPosition(segment.Id, 0);
        var source = new SourceLocation("main.asm", 1, 1);
        var entry = new SourceMapEntry(position, source);

        Assert.Single(new SourceObject(CreateMetadata(), new[] { segment }, sourceMap: new[] { entry }).SourceMap);
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            sourceMap: new[] { entry, new SourceMapEntry(position, new SourceLocation("other.asm", 2, 1)) }));
        Assert.Throws<ArgumentException>(() => new SourceObject(
            CreateMetadata(),
            new[] { segment },
            sourceMap: new[] { new SourceMapEntry(new SegmentPosition(segment.Id, 2), source) }));
        Assert.Throws<ArgumentException>(() => new SourceMapEntry(position, default));
    }

    [Fact]
    public void MetadataRequiresEveryDesignatedField()
    {
        Assert.Throws<ArgumentException>(() => new SourceObjectMetadata("z80", "ohm-z80", "", "1.0.0", Credits));
        Assert.Throws<ArgumentException>(() => new SourceObjectMetadata("z80", "ohm-z80", "1.0", "1.0.0", " "));
    }

    [Fact]
    public void SegmentIdentifierAndPositionValidateTheirValues()
    {
        Assert.Throws<ArgumentException>(() => new SegmentId(" "));
        Assert.Throws<ArgumentException>(() => new SegmentPosition(default, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SegmentPosition(new SegmentId("code"), -1));
        Assert.False(default(SegmentId).IsValid);
        Assert.False(default(SegmentPosition).IsValid);
    }

    private static Segment CreateSegment(string id = "code", int length = 2) =>
        new(new SegmentId(id), SegmentPlacement.Unassigned, new byte[length]);

    private static SourceObjectMetadata CreateMetadata() =>
        new("z80", "ohm-z80", "1.0", "1.0.0", Credits);
}
