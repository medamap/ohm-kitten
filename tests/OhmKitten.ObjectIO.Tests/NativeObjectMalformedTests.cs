using System.Text;
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class NativeObjectMalformedTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public void ShortInputReturnsTruncated(int length)
    {
        var result = CreateFormat().Read(new byte[length]);

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_TRUNCATED", result.Error.Code);
    }

    [Fact]
    public void InflatedSectionLengthReturnsTruncated()
    {
        var format = CreateFormat();
        var file = format.Write(ObjectFixtures.CreateRichObject());
        var headerEnd = ObjectFileEncoding.HeaderEnd(file);
        var length = ObjectFileEncoding.ReadUInt32(file, headerEnd + sizeof(ushort));
        ObjectFileEncoding.WriteUInt32(file.AsSpan(headerEnd + sizeof(ushort)), length + 1000);
        ObjectFileEncoding.RefreshCrc(file);

        var result = format.Read(file);

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_TRUNCATED", result.Error.Code);
    }

    [Fact]
    public void CutHeaderWithFreshChecksumReturnsTruncated()
    {
        var format = CreateFormat();
        var file = format.Write(ObjectFixtures.CreateRichObject());
        var cut = file.Take(ObjectFileEncoding.HeaderEnd(file) - 2).ToArray();
        var repaired = new byte[cut.Length + sizeof(uint)];
        Array.Copy(cut, repaired, cut.Length);
        ObjectFileEncoding.RefreshCrc(repaired);

        var result = format.Read(repaired);

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_TRUNCATED", result.Error.Code);
    }

    [Fact]
    public void BadMagicWinsOverBadChecksum()
    {
        var file = CreateFormat().Write(ObjectFixtures.CreateRichObject());
        file[0] = (byte)'X';

        var result = CreateFormat().Read(file);

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_MAGIC", result.Error.Code);
    }

    [Fact]
    public void FlippedBodyByteReturnsCrcMismatch()
    {
        var file = CreateFormat().Write(ObjectFixtures.CreateRichObject());
        file[10] ^= 0xFF;

        var result = CreateFormat().Read(file);

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_CRC_MISMATCH", result.Error.Code);
    }

    [Fact]
    public void UnknownVersionReturnsBadVersion()
    {
        var builder = CreditedBuilder();
        builder.Version = 2;

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_VERSION", result.Error.Code);
    }

    [Fact]
    public void ReservedFlagBitReturnsBadFlags()
    {
        var builder = new ObjectFileBuilder { Flags = 0x0002 };

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_FLAGS", result.Error.Code);
    }

    [Fact]
    public void MissingCreditWithFlagSetReturnsBadFlags()
    {
        var builder = new ObjectFileBuilder { Flags = 1 };

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_FLAGS", result.Error.Code);
    }

    [Fact]
    public void PresentCreditWithFlagClearReturnsBadFlags()
    {
        var builder = new ObjectFileBuilder { Flags = 0 };
        builder.AddSection(ObjectFileEncoding.SectionCredit, Encoding.UTF8.GetBytes("c"));

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_FLAGS", result.Error.Code);
    }

    [Fact]
    public void DuplicateKnownSectionReturnsDuplicateSection()
    {
        var builder = CreditedBuilder();
        builder.AddSection(ObjectFileEncoding.SectionCredit, Encoding.UTF8.GetBytes("again"));

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_DUPLICATE_SECTION", result.Error.Code);
    }

    [Fact]
    public void PayloadWithTrailingBytesReturnsBadSectionLength()
    {
        var builder = CreditedBuilder();
        var segments = new ObjectFileSink();
        segments.WriteUInt32(1);
        segments.WriteString("s");
        segments.WriteByte(0);
        segments.WriteUInt32(1);
        segments.WriteBytes([0x00]);
        segments.WriteBytes([0x00, 0x00, 0x00, 0x00]);
        builder.AddSection(ObjectFileEncoding.SectionSegments, segments.ToArray());

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_SECTION_LENGTH", result.Error.Code);
    }

    [Fact]
    public void AbsurdEntryCountReturnsBadSectionLengthWithoutAllocating()
    {
        var builder = CreditedBuilder();
        var segments = new ObjectFileSink();
        segments.WriteUInt32(0xFFFFFFFF);
        builder.AddSection(ObjectFileEncoding.SectionSegments, segments.ToArray());

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_SECTION_LENGTH", result.Error.Code);
    }

    [Fact]
    public void InvalidUtf8InHeaderReturnsBadString()
    {
        var builder = CreditedBuilder();
        builder.CpuId = [0xFF, 0xFE];

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_STRING", result.Error.Code);
    }

    [Fact]
    public void InvalidUtf8InsideSectionReturnsBadString()
    {
        var builder = CreditedBuilder();
        var symbols = new ObjectFileSink();
        symbols.WriteUInt32(1);
        symbols.WriteRawString([0xFF]);
        builder.AddSection(ObjectFileEncoding.SectionSymbols, symbols.ToArray());

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_STRING", result.Error.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    public void OutOfRangeFieldReturnsBadValue(int kase)
    {
        var builder = CreditedBuilder();
        switch (kase)
        {
            case 0:
                builder.AddSection(ObjectFileEncoding.SectionSegments, SegmentPayload("s", placementKind: 9));
                break;
            case 1:
                builder.AddSection(ObjectFileEncoding.SectionSegments, AbsoluteSegmentPayload("s", 0x1_0000));
                break;
            case 2:
                builder.AddSection(
                    ObjectFileEncoding.SectionSegments,
                    RelocatableSegmentPayload("s", "g", "e", 0x8000_0000));
                break;
            case 3:
                builder.AddSection(ObjectFileEncoding.SectionSymbols, SymbolPayload("K", kind: 7));
                break;
            case 4:
                builder.AddSection(
                    ObjectFileEncoding.SectionSymbols,
                    InSegmentSymbolPayload("HERE", "s", 0xFFFF_FFFF));
                break;
            case 5:
                builder.AddSection(
                    ObjectFileEncoding.SectionExterns,
                    ExternPayload("R", "s", 0xFFFF_FFFF));
                break;
            case 6:
                builder.AddSection(
                    ObjectFileEncoding.SectionFixups,
                    FixupPayload("s", 0, width: 7, kind: 0, "R"));
                break;
            case 7:
                builder.AddSection(
                    ObjectFileEncoding.SectionFixups,
                    FixupPayload("s", 0, width: 8, kind: 5, "R"));
                break;
            case 8:
                builder.AddSection(
                    ObjectFileEncoding.SectionFixups,
                    FixupPayload("s", 0xFFFF_FFFF, width: 8, kind: 0, "R"));
                break;
            case 9:
                builder.AddSection(
                    ObjectFileEncoding.SectionSourceMap,
                    SourceMapPayload("s", 0xFFFF_FFFF, stringId: 0, line: 1, column: 1));
                break;
            case 10:
                builder.AddSection(
                    ObjectFileEncoding.SectionSourceMap,
                    SourceMapPayload("s", 0, stringId: 9, line: 1, column: 1));
                break;
            case 11:
                builder.AddSection(ObjectFileEncoding.SectionStrings, StringsPayload("a.asm"));
                builder.AddSection(
                    ObjectFileEncoding.SectionSourceMap,
                    SourceMapPayload("s", 0, stringId: 0, line: 0, column: 1));
                break;
            case 12:
                builder.AddSection(ObjectFileEncoding.SectionStrings, StringsPayload("a.asm"));
                builder.AddSection(
                    ObjectFileEncoding.SectionSourceMap,
                    SourceMapPayload("s", 0, stringId: 0, line: 1, column: 0));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kase));
        }

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_BAD_VALUE", result.Error.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ModelViolationReturnsInvalidModel(int kase)
    {
        var builder = CreditedBuilder();
        switch (kase)
        {
            case 0:
                var duplicates = new ObjectFileSink();
                duplicates.WriteUInt32(2);
                WriteUnassignedSegment(duplicates, "s", [0x00]);
                WriteUnassignedSegment(duplicates, "s", [0x00]);
                builder.AddSection(ObjectFileEncoding.SectionSegments, duplicates.ToArray());
                break;
            case 1:
                builder.AddSection(
                    ObjectFileEncoding.SectionSymbols,
                    InSegmentSymbolPayload("HERE", "nosuch", 0));
                break;
            case 2:
                builder.AddSection(
                    ObjectFileEncoding.SectionSegments,
                    SingleSegmentPayload("s", [0x00]));
                builder.AddSection(
                    ObjectFileEncoding.SectionFixups,
                    FixupPayload("s", 0, width: 16, kind: 0, "R"));
                break;
            case 3:
                builder.AddSection(
                    ObjectFileEncoding.SectionSegments,
                    SingleSegmentPayload("s", [0x00]));
                builder.AddSection(
                    ObjectFileEncoding.SectionStrings,
                    StringsPayload("a.asm"));
                builder.AddSection(
                    ObjectFileEncoding.SectionSourceMap,
                    SourceMapPayload("s", 5, stringId: 0, line: 1, column: 1));
                break;
            case 4:
                builder.AddSection(
                    ObjectFileEncoding.SectionSegments,
                    SingleSegmentPayload(string.Empty, [0x00]));
                break;
            case 5:
                builder.AddSection(
                    ObjectFileEncoding.SectionSegments,
                    RelocatableSegmentPayload("s", "g", "e", 0));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kase));
        }

        var result = CreateFormat().Read(builder.Build());

        Assert.True(result.IsFailure);
        Assert.Equal("OBJ_INVALID_MODEL", result.Error.Code);
    }

    private static ObjectFileBuilder CreditedBuilder()
    {
        var builder = new ObjectFileBuilder();
        builder.AddSection(ObjectFileEncoding.SectionCredit, Encoding.UTF8.GetBytes("c"));
        return builder;
    }

    private static byte[] SegmentPayload(string id, byte placementKind)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(id);
        sink.WriteByte(placementKind);
        if (placementKind == 0)
        {
            sink.WriteUInt32(1);
            sink.WriteBytes([0x00]);
        }

        return sink.ToArray();
    }

    private static byte[] AbsoluteSegmentPayload(string id, uint address)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(id);
        sink.WriteByte(1);
        sink.WriteUInt32(address);
        sink.WriteUInt32(0);
        return sink.ToArray();
    }

    private static byte[] RelocatableSegmentPayload(string id, string group, string entry, uint alignment)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(id);
        sink.WriteByte(2);
        sink.WriteString(group);
        sink.WriteString(entry);
        sink.WriteUInt32(alignment);
        sink.WriteUInt32(0);
        return sink.ToArray();
    }

    private static byte[] SingleSegmentPayload(string id, byte[] bytes)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        WriteUnassignedSegment(sink, id, bytes);
        return sink.ToArray();
    }

    private static void WriteUnassignedSegment(ObjectFileSink sink, string id, byte[] bytes)
    {
        sink.WriteString(id);
        sink.WriteByte(0);
        sink.WriteUInt32((uint)bytes.Length);
        sink.WriteBytes(bytes);
    }

    private static byte[] SymbolPayload(string name, byte kind)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(name);
        sink.WriteByte(kind);
        return sink.ToArray();
    }

    private static byte[] InSegmentSymbolPayload(string name, string segmentId, uint offset)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(name);
        sink.WriteByte(1);
        sink.WriteString(segmentId);
        sink.WriteUInt32(offset);
        return sink.ToArray();
    }

    private static byte[] ExternPayload(string name, string segmentId, uint offset)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(name);
        sink.WriteUInt32(1);
        sink.WriteString(segmentId);
        sink.WriteUInt32(offset);
        return sink.ToArray();
    }

    private static byte[] FixupPayload(string segmentId, uint offset, byte width, byte kind, string expression)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(segmentId);
        sink.WriteUInt32(offset);
        sink.WriteByte(width);
        sink.WriteByte(kind);
        sink.WriteString(expression);
        return sink.ToArray();
    }

    private static byte[] SourceMapPayload(string segmentId, uint offset, uint stringId, uint line, uint column)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32(1);
        sink.WriteString(segmentId);
        sink.WriteUInt32(offset);
        sink.WriteUInt32(stringId);
        sink.WriteUInt32(line);
        sink.WriteUInt32(column);
        return sink.ToArray();
    }

    private static byte[] StringsPayload(params string[] names)
    {
        var sink = new ObjectFileSink();
        sink.WriteUInt32((uint)names.Length);
        foreach (var name in names)
        {
            sink.WriteString(name);
        }

        return sink.ToArray();
    }

    private static ISourceObjectFormat CreateFormat()
    {
        using var provider = new ServiceCollection().AddObjectIO().BuildServiceProvider();
        return provider.GetRequiredService<ISourceObjectFormat>();
    }
}
