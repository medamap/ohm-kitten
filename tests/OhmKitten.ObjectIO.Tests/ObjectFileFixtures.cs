using System.Text;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.ObjectIO.Tests;

/// <summary>Independent byte-level helpers for object-format tests (oracle, not product code).</summary>
internal static class ObjectFileEncoding
{
    public const ushort SectionCredit = 1;

    public const ushort SectionSegments = 2;

    public const ushort SectionSymbols = 3;

    public const ushort SectionExterns = 4;

    public const ushort SectionFixups = 5;

    public const ushort SectionSourceMap = 6;

    public const ushort SectionStrings = 7;

    // Bit-by-bit IEEE CRC-32: deliberately table-free so it cross-checks the product code.
    public static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 1 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }

    public static void RefreshCrc(byte[] file)
    {
        var checksum = Crc32(file.AsSpan(0, file.Length - sizeof(uint)));
        WriteUInt32(file.AsSpan(file.Length - sizeof(uint)), checksum);
    }

    public static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset) =>
        (ushort)(data[offset] | (data[offset + 1] << 8));

    public static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) =>
        (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));

    public static void WriteUInt16(Span<byte> data, ushort value)
    {
        data[0] = (byte)value;
        data[1] = (byte)(value >> 8);
    }

    public static void WriteUInt32(Span<byte> data, uint value)
    {
        data[0] = (byte)value;
        data[1] = (byte)(value >> 8);
        data[2] = (byte)(value >> 16);
        data[3] = (byte)(value >> 24);
    }

    public static int HeaderEnd(byte[] file)
    {
        var offset = 4 + sizeof(ushort) + sizeof(ushort);
        offset += sizeof(uint) + (int)ReadUInt32(file, offset);
        offset += sizeof(uint) + (int)ReadUInt32(file, offset);
        return offset;
    }

    public static List<SectionSlice> WalkSections(byte[] file)
    {
        var sections = new List<SectionSlice>();
        var offset = HeaderEnd(file);
        var end = file.Length - sizeof(uint);
        while (offset < end)
        {
            var kind = ReadUInt16(file, offset);
            var length = (int)ReadUInt32(file, offset + sizeof(ushort));
            sections.Add(new SectionSlice(kind, offset + 6, length));
            offset += 6 + length;
        }

        return sections;
    }

    public static byte[] SpliceInsert(byte[] file, int at, byte[] chunk)
    {
        var result = new byte[file.Length + chunk.Length];
        Array.Copy(file, 0, result, 0, at);
        Array.Copy(chunk, 0, result, at, chunk.Length);
        Array.Copy(file, at, result, at + chunk.Length, file.Length - at);
        return result;
    }

    public static string[] DecodeStringsPayload(byte[] file, SectionSlice slice)
    {
        var span = file.AsSpan(slice.PayloadOffset, slice.PayloadLength);
        var count = (int)ReadUInt32(span, 0);
        var names = new string[count];
        var offset = sizeof(uint);
        for (var index = 0; index < count; index++)
        {
            var length = (int)ReadUInt32(span, offset);
            names[index] = Encoding.UTF8.GetString(span.Slice(offset + sizeof(uint), length));
            offset += sizeof(uint) + length;
        }

        return names;
    }

    internal sealed record SectionSlice(ushort Kind, int PayloadOffset, int PayloadLength);
}

/// <summary>Little-endian byte sink for hand-built test files.</summary>
internal sealed class ObjectFileSink
{
    private readonly List<byte> _bytes = new();

    public void WriteByte(byte value) => _bytes.Add(value);

    public void WriteUInt16(ushort value)
    {
        Span<byte> scratch = stackalloc byte[sizeof(ushort)];
        ObjectFileEncoding.WriteUInt16(scratch, value);
        _bytes.AddRange(scratch.ToArray());
    }

    public void WriteUInt32(uint value)
    {
        Span<byte> scratch = stackalloc byte[sizeof(uint)];
        ObjectFileEncoding.WriteUInt32(scratch, value);
        _bytes.AddRange(scratch.ToArray());
    }

    public void WriteInt64(long value)
    {
        var bytes = BitConverter.GetBytes(value);
        if (!BitConverter.IsLittleEndian)
        {
            Array.Reverse(bytes);
        }

        _bytes.AddRange(bytes);
    }

    public void WriteBytes(ReadOnlySpan<byte> values)
    {
        foreach (var value in values)
        {
            _bytes.Add(value);
        }
    }

    public void WriteString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteUInt32((uint)bytes.Length);
        WriteBytes(bytes);
    }

    public void WriteRawString(byte[] bytes)
    {
        WriteUInt32((uint)bytes.Length);
        WriteBytes(bytes);
    }

    public byte[] ToArray() => _bytes.ToArray();
}

/// <summary>Builds complete object files from scratch for reader tests.</summary>
internal sealed class ObjectFileBuilder
{
    private readonly List<(ushort Kind, byte[] Payload)> _sections = new();

    public ushort Version { get; set; } = 1;

    public ushort Flags { get; set; } = 1;

    public byte[] CpuId { get; set; } = Encoding.UTF8.GetBytes("z80");

    public byte[] DialectId { get; set; } = Encoding.UTF8.GetBytes("ohm-z80");

    public void AddSection(ushort kind, byte[] payload) => _sections.Add((kind, payload));

    public byte[] Build()
    {
        var sink = new ObjectFileSink();
        sink.WriteBytes([(byte)'O', (byte)'H', (byte)'M', (byte)'O']);
        sink.WriteUInt16(Version);
        sink.WriteUInt16(Flags);
        sink.WriteRawString(CpuId);
        sink.WriteRawString(DialectId);
        foreach (var (kind, payload) in _sections)
        {
            sink.WriteUInt16(kind);
            sink.WriteUInt32((uint)payload.Length);
            sink.WriteBytes(payload);
        }

        var body = sink.ToArray();
        sink.WriteUInt32(ObjectFileEncoding.Crc32(body));
        return sink.ToArray();
    }
}

/// <summary>Shared source-object fixtures for format tests.</summary>
internal static class ObjectFixtures
{
    public const string CustomCredits = "Test credits: テスト用クレジット文";

    public const string FirstSource = "main.asm";

    public const string SecondSource = "sub.asm";

    public static SourceObject CreateRichObject() => new(
        new SourceObjectMetadata("z80", "ohm-z80", "9.9", "9.9.9", CustomCredits),
        new[]
        {
            new Segment(
                new SegmentId("code"),
                SegmentPlacement.Relocatable("FUNCTION", "START", 16),
                new byte[] { 0xAF, 0xC9, 0x00 }),
            new Segment(
                new SegmentId("data"),
                SegmentPlacement.AtAddress(new Address(0x4000)),
                new byte[] { 0x01, 0x02 }),
            new Segment(new SegmentId("bss"), SegmentPlacement.Unassigned, Array.Empty<byte>()),
        },
        // Deliberately unsorted: the writer must preserve model order, not sort it.
        new[]
        {
            new PublicSymbol("START", new SymbolValue.InSegment(new SegmentPosition(new SegmentId("code"), 0))),
            new PublicSymbol("CONST", new SymbolValue.Absolute(-5)),
            new PublicSymbol("BIG", new SymbolValue.Absolute(0x1_0000_0000L)),
        },
        new[]
        {
            new ExternalReference("ROUTINE", new[]
            {
                new SegmentPosition(new SegmentId("code"), 1),
                new SegmentPosition(new SegmentId("data"), 0),
            }),
            new ExternalReference("EMPTY"),
        },
        new[]
        {
            new Fixup(new SegmentPosition(new SegmentId("code"), 0), FixupWidth.Bits16, FixupKind.Absolute, "ROUTINE+2"),
            new Fixup(new SegmentPosition(new SegmentId("data"), 1), FixupWidth.Bits8, FixupKind.Relative, "LOOP"),
        },
        new[]
        {
            new SourceMapEntry(new SegmentPosition(new SegmentId("code"), 0), new SourceLocation(FirstSource, 3, 1)),
            new SourceMapEntry(new SegmentPosition(new SegmentId("code"), 1), new SourceLocation(SecondSource, 10, 5)),
            new SourceMapEntry(new SegmentPosition(new SegmentId("data"), 0), new SourceLocation(FirstSource, 4, 2)),
        });

    public static SourceObject CreateMinimalObject() => new(
        new SourceObjectMetadata("z80", "ohm-z80", "1.0", "1.0.0", CustomCredits),
        Array.Empty<Segment>());
}
