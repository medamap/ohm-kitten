using System.Text;
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class NativeObjectRoundTripTests
{
    [Fact]
    public void RichObjectSurvivesWriteReadRoundTrip()
    {
        var format = CreateFormat();
        var source = ObjectFixtures.CreateRichObject();

        var result = format.Read(format.Write(source));

        Assert.True(result.IsSuccess);
        SourceObjectAssertions.Equal(ObjectFixtures.CreateRichObject(), source);
        SourceObjectAssertions.Equal(SourceObjectAssertions.WithDefaultedVersions(source), result.Value);
    }

    [Fact]
    public void MinimalObjectSurvivesRoundTripWithOnlyCreditSection()
    {
        var format = CreateFormat();
        var source = ObjectFixtures.CreateMinimalObject();

        var bytes = format.Write(source);
        var result = format.Read(bytes);

        Assert.True(result.IsSuccess);
        SourceObjectAssertions.Equal(SourceObjectAssertions.WithDefaultedVersions(source), result.Value);
        var sections = ObjectFileEncoding.WalkSections(bytes);
        Assert.Equal(
            new[] { ObjectFileEncoding.SectionCredit },
            sections.Select(section => section.Kind).ToArray());
    }

    [Fact]
    public void WriterStoresIndependentlyVerifiableChecksum()
    {
        var bytes = CreateFormat().Write(ObjectFixtures.CreateRichObject());

        var stored = ObjectFileEncoding.ReadUInt32(bytes, bytes.Length - sizeof(uint));
        Assert.Equal(ObjectFileEncoding.Crc32(bytes.AsSpan(0, bytes.Length - sizeof(uint))), stored);
    }

    [Fact]
    public void IndependentCrcMatchesStandardCheckValue()
    {
        var bytes = Encoding.UTF8.GetBytes("123456789");

        Assert.Equal(0xCBF43926u, ObjectFileEncoding.Crc32(bytes));
    }

    [Fact]
    public void FileBuiltWithoutCreditSectionReadsBackWithFixedCredits()
    {
        var headerOnly = new ObjectFileBuilder { Flags = 0 }.Build();

        var result = CreateFormat().Read(headerOnly);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            "原作者：大貫信昭（OHM-Z80）、監督：ぽっぽ、マネージャー：藤堂胡桃、実装担当：雪代 晶、ピック",
            result.Value.Metadata.Credits);
        Assert.Empty(result.Value.Segments);
    }

    [Fact]
    public void UnknownSectionIsSkippedByLength()
    {
        var format = CreateFormat();
        var source = ObjectFixtures.CreateRichObject();
        var bytes = format.Write(source);
        var mystery = new ObjectFileSink();
        mystery.WriteUInt16(0xBEEF);
        mystery.WriteUInt32(3);
        mystery.WriteBytes([(byte)'x', (byte)'y', (byte)'z']);
        var spliced = ObjectFileEncoding.SpliceInsert(bytes, ObjectFileEncoding.HeaderEnd(bytes), mystery.ToArray());
        ObjectFileEncoding.RefreshCrc(spliced);

        var result = format.Read(spliced);

        Assert.True(result.IsSuccess);
        SourceObjectAssertions.Equal(SourceObjectAssertions.WithDefaultedVersions(source), result.Value);
    }

    [Fact]
    public void IndependentlyBuiltFileReadsBackWithExpectedContent()
    {
        var builder = new ObjectFileBuilder();
        builder.AddSection(
            ObjectFileEncoding.SectionCredit,
            Encoding.UTF8.GetBytes(ObjectFixtures.CustomCredits));

        var segments = new ObjectFileSink();
        segments.WriteUInt32(1);
        segments.WriteString("s");
        segments.WriteByte(0);
        segments.WriteUInt32(3);
        segments.WriteBytes([0x01, 0x02, 0x03]);
        builder.AddSection(ObjectFileEncoding.SectionSegments, segments.ToArray());

        var symbols = new ObjectFileSink();
        symbols.WriteUInt32(2);
        symbols.WriteString("K");
        symbols.WriteByte(0);
        symbols.WriteInt64(-1);
        symbols.WriteString("HERE");
        symbols.WriteByte(1);
        symbols.WriteString("s");
        symbols.WriteUInt32(2);
        builder.AddSection(ObjectFileEncoding.SectionSymbols, symbols.ToArray());

        var strings = new ObjectFileSink();
        strings.WriteUInt32(1);
        strings.WriteString("a.asm");
        builder.AddSection(ObjectFileEncoding.SectionStrings, strings.ToArray());

        var sourceMap = new ObjectFileSink();
        sourceMap.WriteUInt32(1);
        sourceMap.WriteString("s");
        sourceMap.WriteUInt32(0);
        sourceMap.WriteUInt32(0);
        sourceMap.WriteUInt32(7);
        sourceMap.WriteUInt32(3);
        builder.AddSection(ObjectFileEncoding.SectionSourceMap, sourceMap.ToArray());

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsSuccess);
        var actual = result.Value;
        Assert.Equal("z80", actual.Metadata.CpuId);
        Assert.Equal("ohm-z80", actual.Metadata.DialectId);
        Assert.Equal(ObjectFixtures.CustomCredits, actual.Metadata.Credits);
        var segment = Assert.Single(actual.Segments);
        Assert.Equal(new SegmentId("s"), segment.Id);
        Assert.Equal(SegmentPlacementKind.Unassigned, segment.Placement.Kind);
        Assert.Equal(new byte[] { 0x01, 0x02, 0x03 }, segment.Bytes.ToArray());
        Assert.Equal(2, actual.PublicSymbols.Count);
        Assert.Equal("K", actual.PublicSymbols[0].Name);
        Assert.Equal(new SymbolValue.Absolute(-1), actual.PublicSymbols[0].Value);
        Assert.Equal("HERE", actual.PublicSymbols[1].Name);
        Assert.Equal(
            new SymbolValue.InSegment(new SegmentPosition(new SegmentId("s"), 2)),
            actual.PublicSymbols[1].Value);
        var entry = Assert.Single(actual.SourceMap);
        Assert.Equal(new SegmentPosition(new SegmentId("s"), 0), entry.Position);
        Assert.Equal(new SourceLocation("a.asm", 7, 3), entry.SourceLocation);
    }

    [Fact]
    public void WriteRejectsNullSourceObject()
    {
        Assert.Throws<ArgumentNullException>(() => CreateFormat().Write(null!));
    }

    private static ISourceObjectFormat CreateFormat()
    {
        using var provider = new ServiceCollection().AddObjectIO().BuildServiceProvider();
        return provider.GetRequiredService<ISourceObjectFormat>();
    }
}
