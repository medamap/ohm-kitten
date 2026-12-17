using System.Text;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;
using Xunit;

namespace OhmKitten.Library.Tests;

/// <summary>Test-only member codec: a complete SourceObject round-trip independent of OHMO.</summary>
/// <remarks>
/// The production codec is an ObjectIO-backed adapter wired at the composition
/// root (M5). This fake keeps the Library tests sibling-free while still
/// exercising the archive framing with real model objects.
/// </remarks>
internal sealed class FakeSourceObjectCodec : ISourceObjectCodec
{
    private static readonly byte[] Magic = [(byte)'F', (byte)'K', (byte)'O', (byte)'B'];

    public Result<SourceObject> Decode(ReadOnlySpan<byte> data)
    {
        var reader = new FakeCodecReader(data);
        if (!reader.TryReadBytes(Magic.Length, out var magic) || !magic.SequenceEqual(Magic))
        {
            return Result<SourceObject>.Failure(FakeCodecErrors.BadMagic());
        }

        if (!TryReadString(ref reader, out var cpuId)
            || !TryReadString(ref reader, out var dialectId)
            || !TryReadString(ref reader, out var dialectVersion)
            || !TryReadString(ref reader, out var generatorVersion)
            || !TryReadString(ref reader, out var credits))
        {
            return Result<SourceObject>.Failure(reader.HadBadString
                ? FakeCodecErrors.BadString()
                : FakeCodecErrors.Truncated());
        }

        var segments = DecodeSegments(ref reader);
        if (segments.IsFailure)
        {
            return Result<SourceObject>.Failure(segments.Error);
        }

        var symbols = DecodeSymbols(ref reader);
        if (symbols.IsFailure)
        {
            return Result<SourceObject>.Failure(symbols.Error);
        }

        var externs = DecodeExterns(ref reader);
        if (externs.IsFailure)
        {
            return Result<SourceObject>.Failure(externs.Error);
        }

        var fixups = DecodeFixups(ref reader);
        if (fixups.IsFailure)
        {
            return Result<SourceObject>.Failure(fixups.Error);
        }

        var sourceMap = DecodeSourceMap(ref reader);
        if (sourceMap.IsFailure)
        {
            return Result<SourceObject>.Failure(sourceMap.Error);
        }

        if (reader.Remaining != 0)
        {
            return Result<SourceObject>.Failure(FakeCodecErrors.BadValue("trailing bytes"));
        }

        try
        {
            return Result<SourceObject>.Success(new SourceObject(
                new SourceObjectMetadata(cpuId, dialectId, dialectVersion, generatorVersion, credits),
                segments.Value,
                symbols.Value,
                externs.Value,
                fixups.Value,
                sourceMap.Value));
        }
        catch (ArgumentException exception)
        {
            return Result<SourceObject>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
        }
    }

    public byte[] Encode(SourceObject sourceObject)
    {
        ArgumentNullException.ThrowIfNull(sourceObject);

        var sink = new LibraryFileSink();
        sink.WriteBytes(Magic);
        sink.WriteString(sourceObject.Metadata.CpuId);
        sink.WriteString(sourceObject.Metadata.DialectId);
        sink.WriteString(sourceObject.Metadata.DialectVersion);
        sink.WriteString(sourceObject.Metadata.GeneratorVersion);
        sink.WriteString(sourceObject.Metadata.Credits);

        sink.WriteUInt32((uint)sourceObject.Segments.Count);
        foreach (var segment in sourceObject.Segments)
        {
            sink.WriteString(segment.Id.Value);
            switch (segment.Placement.Kind)
            {
                case SegmentPlacementKind.Unassigned:
                    sink.WriteByte(0);
                    break;
                case SegmentPlacementKind.Absolute when segment.Placement.StartAddress is { } startAddress:
                    sink.WriteByte(1);
                    sink.WriteUInt16(startAddress.Value);
                    break;
                case SegmentPlacementKind.Relocatable:
                    sink.WriteByte(2);
                    sink.WriteString(segment.Placement.GroupName!);
                    sink.WriteString(segment.Placement.EntryLabel!);
                    sink.WriteUInt32((uint)segment.Placement.Alignment!.Value);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(sourceObject));
            }

            sink.WriteLengthPrefixedBytes(segment.Bytes.Span);
        }

        sink.WriteUInt32((uint)sourceObject.PublicSymbols.Count);
        foreach (var symbol in sourceObject.PublicSymbols)
        {
            sink.WriteString(symbol.Name);
            switch (symbol.Value)
            {
                case SymbolValue.Absolute absolute:
                    sink.WriteByte(0);
                    sink.WriteInt64(absolute.Value);
                    break;
                case SymbolValue.InSegment inSegment:
                    sink.WriteByte(1);
                    WritePosition(sink, inSegment.Position);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(sourceObject));
            }
        }

        sink.WriteUInt32((uint)sourceObject.ExternalReferences.Count);
        foreach (var external in sourceObject.ExternalReferences)
        {
            sink.WriteString(external.Name);
            sink.WriteUInt32((uint)external.UseSites.Count);
            foreach (var site in external.UseSites)
            {
                WritePosition(sink, site);
            }
        }

        sink.WriteUInt32((uint)sourceObject.Fixups.Count);
        foreach (var fixup in sourceObject.Fixups)
        {
            WritePosition(sink, fixup.Position);
            sink.WriteByte((byte)fixup.Width);
            sink.WriteByte((byte)fixup.Kind);
            sink.WriteString(fixup.ExpressionText);
        }

        sink.WriteUInt32((uint)sourceObject.SourceMap.Count);
        foreach (var entry in sourceObject.SourceMap)
        {
            WritePosition(sink, entry.Position);
            sink.WriteString(entry.SourceLocation.SourceName);
            sink.WriteUInt32((uint)entry.SourceLocation.Line);
            sink.WriteUInt32((uint)entry.SourceLocation.Column);
        }

        return sink.ToArray();
    }

    private static void WritePosition(LibraryFileSink sink, SegmentPosition position)
    {
        sink.WriteString(position.SegmentId.Value);
        sink.WriteUInt32((uint)position.Offset);
    }

    private static bool TryReadString(ref FakeCodecReader reader, out string value)
    {
        value = string.Empty;
        if (!reader.TryReadLengthPrefixedBytes(out var bytes))
        {
            return false;
        }

        return reader.TryDecodeUtf8(bytes, out value);
    }

    private static bool TryReadUInt16(ref FakeCodecReader reader, out ushort value)
    {
        value = 0;
        if (!reader.TryReadBytes(sizeof(ushort), out var span))
        {
            return false;
        }

        value = (ushort)(span[0] | (span[1] << 8));
        return true;
    }

    private static bool TryReadPosition(ref FakeCodecReader reader, out SegmentPosition position)
    {
        position = default;
        if (!TryReadString(ref reader, out var segmentId) || !reader.TryReadUInt32(out var offset))
        {
            return false;
        }

        try
        {
            position = new SegmentPosition(new SegmentId(segmentId), (int)offset);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static Result<Segment[]> DecodeSegments(ref FakeCodecReader reader)
    {
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<Segment[]>.Failure(FakeCodecErrors.Truncated());
        }

        var segments = new List<Segment>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadString(ref reader, out var id)
                || !reader.TryReadByte(out var placementKind))
            {
                return Result<Segment[]>.Failure(reader.HadBadString
                    ? FakeCodecErrors.BadString()
                    : FakeCodecErrors.Truncated());
            }

            SegmentPlacement placement;
            switch (placementKind)
            {
                case 0:
                    placement = SegmentPlacement.Unassigned;
                    break;
                case 1:
                    if (!TryReadUInt16(ref reader, out var address))
                    {
                        return Result<Segment[]>.Failure(FakeCodecErrors.Truncated());
                    }

                    placement = SegmentPlacement.AtAddress(new Address(address));
                    break;
                case 2:
                    if (!TryReadString(ref reader, out var group)
                        || !TryReadString(ref reader, out var entry)
                        || !reader.TryReadUInt32(out var alignment))
                    {
                        return Result<Segment[]>.Failure(reader.HadBadString
                            ? FakeCodecErrors.BadString()
                            : FakeCodecErrors.Truncated());
                    }

                    try
                    {
                        placement = SegmentPlacement.Relocatable(group, entry, (int)alignment);
                    }
                    catch (ArgumentException exception)
                    {
                        return Result<Segment[]>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
                    }

                    break;
                default:
                    return Result<Segment[]>.Failure(FakeCodecErrors.BadValue($"placement kind {placementKind}"));
            }

            if (!reader.TryReadLengthPrefixedBytes(out var bytes))
            {
                return Result<Segment[]>.Failure(FakeCodecErrors.Truncated());
            }

            try
            {
                segments.Add(new Segment(new SegmentId(id), placement, bytes));
            }
            catch (ArgumentException exception)
            {
                return Result<Segment[]>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
            }
        }

        return Result<Segment[]>.Success(segments.ToArray());
    }

    private static Result<PublicSymbol[]> DecodeSymbols(ref FakeCodecReader reader)
    {
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<PublicSymbol[]>.Failure(FakeCodecErrors.Truncated());
        }

        var symbols = new List<PublicSymbol>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadString(ref reader, out var name) || !reader.TryReadByte(out var kind))
            {
                return Result<PublicSymbol[]>.Failure(reader.HadBadString
                    ? FakeCodecErrors.BadString()
                    : FakeCodecErrors.Truncated());
            }

            SymbolValue value;
            switch (kind)
            {
                case 0:
                    if (!reader.TryReadInt64(out var absolute))
                    {
                        return Result<PublicSymbol[]>.Failure(FakeCodecErrors.Truncated());
                    }

                    value = new SymbolValue.Absolute(absolute);
                    break;
                case 1:
                    if (!TryReadPosition(ref reader, out var position))
                    {
                        return Result<PublicSymbol[]>.Failure(reader.HadBadString
                            ? FakeCodecErrors.BadString()
                            : FakeCodecErrors.Truncated());
                    }

                    value = new SymbolValue.InSegment(position);
                    break;
                default:
                    return Result<PublicSymbol[]>.Failure(FakeCodecErrors.BadValue($"symbol kind {kind}"));
            }

            try
            {
                symbols.Add(new PublicSymbol(name, value));
            }
            catch (ArgumentException exception)
            {
                return Result<PublicSymbol[]>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
            }
        }

        return Result<PublicSymbol[]>.Success(symbols.ToArray());
    }

    private static Result<ExternalReference[]> DecodeExterns(ref FakeCodecReader reader)
    {
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<ExternalReference[]>.Failure(FakeCodecErrors.Truncated());
        }

        var externs = new List<ExternalReference>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadString(ref reader, out var name) || !reader.TryReadUInt32(out var siteCount))
            {
                return Result<ExternalReference[]>.Failure(reader.HadBadString
                    ? FakeCodecErrors.BadString()
                    : FakeCodecErrors.Truncated());
            }

            var sites = new List<SegmentPosition>();
            for (var sitesRemaining = siteCount; sitesRemaining > 0; sitesRemaining--)
            {
                if (!TryReadPosition(ref reader, out var site))
                {
                    return Result<ExternalReference[]>.Failure(reader.HadBadString
                        ? FakeCodecErrors.BadString()
                        : FakeCodecErrors.Truncated());
                }

                sites.Add(site);
            }

            try
            {
                externs.Add(new ExternalReference(name, sites));
            }
            catch (ArgumentException exception)
            {
                return Result<ExternalReference[]>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
            }
        }

        return Result<ExternalReference[]>.Success(externs.ToArray());
    }

    private static Result<Fixup[]> DecodeFixups(ref FakeCodecReader reader)
    {
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<Fixup[]>.Failure(FakeCodecErrors.Truncated());
        }

        var fixups = new List<Fixup>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadPosition(ref reader, out var position)
                || !reader.TryReadByte(out var width)
                || !reader.TryReadByte(out var kind)
                || !TryReadString(ref reader, out var expression))
            {
                return Result<Fixup[]>.Failure(reader.HadBadString
                    ? FakeCodecErrors.BadString()
                    : FakeCodecErrors.Truncated());
            }

            if (width is not 8 and not 16)
            {
                return Result<Fixup[]>.Failure(FakeCodecErrors.BadValue($"fixup width {width}"));
            }

            if (kind is not 0 and not 1)
            {
                return Result<Fixup[]>.Failure(FakeCodecErrors.BadValue($"fixup kind {kind}"));
            }

            try
            {
                fixups.Add(new Fixup(
                    position,
                    (FixupWidth)width,
                    (FixupKind)kind,
                    expression));
            }
            catch (ArgumentException exception)
            {
                return Result<Fixup[]>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
            }
        }

        return Result<Fixup[]>.Success(fixups.ToArray());
    }

    private static Result<SourceMapEntry[]> DecodeSourceMap(ref FakeCodecReader reader)
    {
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<SourceMapEntry[]>.Failure(FakeCodecErrors.Truncated());
        }

        var entries = new List<SourceMapEntry>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadPosition(ref reader, out var position)
                || !TryReadString(ref reader, out var sourceName)
                || !reader.TryReadUInt32(out var line)
                || !reader.TryReadUInt32(out var column))
            {
                return Result<SourceMapEntry[]>.Failure(reader.HadBadString
                    ? FakeCodecErrors.BadString()
                    : FakeCodecErrors.Truncated());
            }

            try
            {
                entries.Add(new SourceMapEntry(
                    position, new SourceLocation(sourceName, (int)line, (int)column)));
            }
            catch (ArgumentException exception)
            {
                return Result<SourceMapEntry[]>.Failure(FakeCodecErrors.InvalidModel(exception.Message));
            }
        }

        return Result<SourceMapEntry[]>.Success(entries.ToArray());
    }
}

/// <summary>Structured failures of the test-only member codec.</summary>
internal static class FakeCodecErrors
{
    public static Error BadMagic() => new("FAKE_BAD_MAGIC", "Not a fake member payload.");

    public static Error Truncated() => new("FAKE_TRUNCATED", "The fake member payload ends early.");

    public static Error BadString() => new("FAKE_BAD_STRING", "A fake member field is not valid UTF-8.");

    public static Error BadValue(string detail) => new("FAKE_BAD_VALUE", $"A fake member field is out of range: {detail}.");

    public static Error InvalidModel(string detail) => new("FAKE_INVALID_MODEL", $"The fake member violates model invariants: {detail}.");
}

/// <summary>Bounds-checked cursor for the fake member payload.</summary>
internal ref struct FakeCodecReader
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly ReadOnlySpan<byte> _data;
    private int _position;

    public FakeCodecReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _position = 0;
        HadBadString = false;
    }

    public readonly int Remaining => _data.Length - _position;

    public bool HadBadString { get; private set; }

    public bool TryReadByte(out byte value)
    {
        if (Remaining < sizeof(byte))
        {
            value = 0;
            return false;
        }

        value = _data[_position];
        _position += sizeof(byte);
        return true;
    }

    public bool TryReadUInt32(out uint value)
    {
        if (!TryReadSpan(sizeof(uint), out var span))
        {
            value = 0;
            return false;
        }

        value = (uint)(span[0] | (span[1] << 8) | (span[2] << 16) | (span[3] << 24));
        return true;
    }

    public bool TryReadInt64(out long value)
    {
        if (!TryReadSpan(sizeof(long), out var span))
        {
            value = 0;
            return false;
        }

        var bytes = span.ToArray();
        if (!BitConverter.IsLittleEndian)
        {
            Array.Reverse(bytes);
        }

        value = BitConverter.ToInt64(bytes);
        return true;
    }

    public bool TryReadBytes(int count, out ReadOnlySpan<byte> span) => TryReadSpan(count, out span);

    public bool TryReadLengthPrefixedBytes(out ReadOnlySpan<byte> span)
    {
        if (!TryReadUInt32(out var count) || count > Remaining)
        {
            span = default;
            return false;
        }

        return TryReadSpan((int)count, out span);
    }

    public bool TryDecodeUtf8(ReadOnlySpan<byte> span, out string value)
    {
        try
        {
            value = StrictUtf8.GetString(span);
            return true;
        }
        catch (DecoderFallbackException)
        {
            HadBadString = true;
            value = string.Empty;
            return false;
        }
    }

    private bool TryReadSpan(int count, out ReadOnlySpan<byte> span)
    {
        if (count < 0 || count > Remaining)
        {
            span = default;
            return false;
        }

        span = _data.Slice(_position, count);
        _position += count;
        return true;
    }
}

/// <summary>Independent byte-level helpers for library-format tests (oracle, not product code).</summary>
internal static class LibraryFileEncoding
{
    public const ushort SectionModules = 1;

    public const ushort SectionIndex = 2;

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

    public static int HeaderEnd(byte[] file) => 4 + sizeof(ushort) + sizeof(ushort);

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

    public static string[] DecodeModuleNames(byte[] file, SectionSlice slice)
    {
        var span = file.AsSpan(slice.PayloadOffset, slice.PayloadLength);
        var codec = new FakeCodecReader(span);
        if (!codec.TryReadUInt32(out var count))
        {
            throw new InvalidOperationException("Cannot decode the MODULES payload.");
        }

        var names = new string[count];
        for (var index = 0; index < count; index++)
        {
            if (!codec.TryReadLengthPrefixedBytes(out var nameBytes)
                || !codec.TryDecodeUtf8(nameBytes, out names[index])
                || !codec.TryReadLengthPrefixedBytes(out _))
            {
                throw new InvalidOperationException("Cannot decode the MODULES payload.");
            }
        }

        return names;
    }

    public static (string Symbol, uint Position)[] DecodeIndexEntries(byte[] file, SectionSlice slice)
    {
        var span = file.AsSpan(slice.PayloadOffset, slice.PayloadLength);
        var codec = new FakeCodecReader(span);
        if (!codec.TryReadUInt32(out var count))
        {
            throw new InvalidOperationException("Cannot decode the INDEX payload.");
        }

        var entries = new (string Symbol, uint Position)[count];
        for (var index = 0; index < count; index++)
        {
            if (!codec.TryReadLengthPrefixedBytes(out var nameBytes)
                || !codec.TryDecodeUtf8(nameBytes, out var name)
                || !codec.TryReadUInt32(out var position))
            {
                throw new InvalidOperationException("Cannot decode the INDEX payload.");
            }

            entries[index] = (name, position);
        }

        return entries;
    }

    internal sealed record SectionSlice(ushort Kind, int PayloadOffset, int PayloadLength);
}

/// <summary>Little-endian byte sink for hand-built test files.</summary>
internal sealed class LibraryFileSink
{
    private readonly List<byte> _bytes = new();

    public void WriteByte(byte value) => _bytes.Add(value);

    public void WriteUInt16(ushort value)
    {
        Span<byte> scratch = stackalloc byte[sizeof(ushort)];
        LibraryFileEncoding.WriteUInt16(scratch, value);
        _bytes.AddRange(scratch.ToArray());
    }

    public void WriteUInt32(uint value)
    {
        Span<byte> scratch = stackalloc byte[sizeof(uint)];
        LibraryFileEncoding.WriteUInt32(scratch, value);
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

    public void WriteLengthPrefixedBytes(ReadOnlySpan<byte> values)
    {
        WriteUInt32((uint)values.Length);
        WriteBytes(values);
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

/// <summary>Builds complete library files from scratch for reader tests.</summary>
internal sealed class LibraryFileBuilder
{
    private readonly List<(ushort Kind, byte[] Payload)> _sections = new();

    public ushort Version { get; set; } = 1;

    public ushort Flags { get; set; } = 0;

    public void AddSection(ushort kind, byte[] payload) => _sections.Add((kind, payload));

    public byte[] Build()
    {
        var sink = new LibraryFileSink();
        sink.WriteBytes([(byte)'O', (byte)'H', (byte)'M', (byte)'L']);
        sink.WriteUInt16(Version);
        sink.WriteUInt16(Flags);
        foreach (var (kind, payload) in _sections)
        {
            sink.WriteUInt16(kind);
            sink.WriteUInt32((uint)payload.Length);
            sink.WriteBytes(payload);
        }

        var body = sink.ToArray();
        sink.WriteUInt32(LibraryFileEncoding.Crc32(body));
        return sink.ToArray();
    }
}

/// <summary>Shared archive fixtures for library tests.</summary>
internal static class LibraryFixtures
{
    public static SourceObjectMetadata CreateMetadata() =>
        new("z80", "ohm-z80", "1.0", "1.0.0", "Test credits");

    public static SourceObject CreateObject(
        string[]? publics = null,
        string[]? externs = null,
        byte[]? bytes = null)
    {
        var code = new SegmentId("code");
        var symbols = (publics ?? Array.Empty<string>())
            .Select((name, index) => new PublicSymbol(
                name, new SymbolValue.InSegment(new SegmentPosition(code, index))))
            .ToArray();
        var references = (externs ?? Array.Empty<string>())
            .Select(name => new ExternalReference(name))
            .ToArray();
        var body = bytes ?? new byte[] { 0x00, 0x01, 0x02, 0x03 };
        return new SourceObject(
            CreateMetadata(),
            new[] { new Segment(code, SegmentPlacement.Unassigned, body) },
            symbols,
            references);
    }

    public static LibraryModule Module(string name, SourceObject sourceObject) =>
        new(name, sourceObject);

    public static SourceObject CreateRichObject() => new(
        new SourceObjectMetadata("z80", "ohm-z80", "9.9", "9.9.9", "Rich credits: テスト用"),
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
            new SourceMapEntry(new SegmentPosition(new SegmentId("code"), 0), new SourceLocation("main.asm", 3, 1)),
            new SourceMapEntry(new SegmentPosition(new SegmentId("code"), 1), new SourceLocation("sub.asm", 10, 5)),
            new SourceMapEntry(new SegmentPosition(new SegmentId("data"), 0), new SourceLocation("main.asm", 4, 2)),
        });

    public static byte[] ModulesPayload(params (string Name, byte[] Member)[] modules)
    {
        var sink = new LibraryFileSink();
        sink.WriteUInt32((uint)modules.Length);
        foreach (var (name, member) in modules)
        {
            sink.WriteString(name);
            sink.WriteLengthPrefixedBytes(member);
        }

        return sink.ToArray();
    }

    public static byte[] IndexPayload(params (string Symbol, uint Position)[] entries)
    {
        var sink = new LibraryFileSink();
        sink.WriteUInt32((uint)entries.Length);
        foreach (var (symbol, position) in entries)
        {
            sink.WriteString(symbol);
            sink.WriteUInt32(position);
        }

        return sink.ToArray();
    }
}

/// <summary>Structural assertions over decoded models.</summary>
internal static class LibraryAssertions
{
    public static void AssertEqual(SourceObject expected, SourceObject actual)
    {
        Assert.Equal(expected.Metadata.CpuId, actual.Metadata.CpuId);
        Assert.Equal(expected.Metadata.DialectId, actual.Metadata.DialectId);
        Assert.Equal(expected.Metadata.DialectVersion, actual.Metadata.DialectVersion);
        Assert.Equal(expected.Metadata.GeneratorVersion, actual.Metadata.GeneratorVersion);
        Assert.Equal(expected.Metadata.Credits, actual.Metadata.Credits);

        Assert.Equal(expected.Segments.Count, actual.Segments.Count);
        for (var index = 0; index < expected.Segments.Count; index++)
        {
            var left = expected.Segments[index];
            var right = actual.Segments[index];
            Assert.Equal(left.Id, right.Id);
            Assert.Equal(left.Placement.Kind, right.Placement.Kind);
            Assert.Equal(left.Placement.StartAddress, right.Placement.StartAddress);
            Assert.Equal(left.Placement.GroupName, right.Placement.GroupName);
            Assert.Equal(left.Placement.EntryLabel, right.Placement.EntryLabel);
            Assert.Equal(left.Placement.Alignment, right.Placement.Alignment);
            Assert.Equal(left.Bytes.ToArray(), right.Bytes.ToArray());
        }

        string Describe(SymbolValue value) => value switch
        {
            SymbolValue.Absolute absolute => $"abs:{absolute.Value}",
            SymbolValue.InSegment inSegment => $"seg:{inSegment.Position.SegmentId.Value}@{inSegment.Position.Offset}",
            _ => throw new InvalidOperationException("Unknown symbol value."),
        };
        Assert.Equal(
            expected.PublicSymbols.Select(symbol => $"{symbol.Name}={Describe(symbol.Value)}").ToArray(),
            actual.PublicSymbols.Select(symbol => $"{symbol.Name}={Describe(symbol.Value)}").ToArray());

        string DescribeSite(SegmentPosition site) => $"{site.SegmentId.Value}@{site.Offset}";
        Assert.Equal(
            expected.ExternalReferences.Select(external =>
                $"{external.Name}:[{string.Join(",", external.UseSites.Select(DescribeSite))}]").ToArray(),
            actual.ExternalReferences.Select(external =>
                $"{external.Name}:[{string.Join(",", external.UseSites.Select(DescribeSite))}]").ToArray());

        Assert.Equal(
            expected.Fixups.Select(fixup =>
                $"{DescribeSite(fixup.Position)}/{(int)fixup.Width}/{(int)fixup.Kind}/{fixup.ExpressionText}").ToArray(),
            actual.Fixups.Select(fixup =>
                $"{DescribeSite(fixup.Position)}/{(int)fixup.Width}/{(int)fixup.Kind}/{fixup.ExpressionText}").ToArray());

        Assert.Equal(
            expected.SourceMap.Select(entry =>
                $"{DescribeSite(entry.Position)}/{entry.SourceLocation.SourceName}:{entry.SourceLocation.Line}:{entry.SourceLocation.Column}").ToArray(),
            actual.SourceMap.Select(entry =>
                $"{DescribeSite(entry.Position)}/{entry.SourceLocation.SourceName}:{entry.SourceLocation.Line}:{entry.SourceLocation.Column}").ToArray());
    }

    public static void AssertEqualModules(
        IReadOnlyList<LibraryModule> expected,
        IReadOnlyList<LibraryModule> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var index = 0; index < expected.Count; index++)
        {
            Assert.Equal(expected[index].ModuleName, actual[index].ModuleName);
            AssertEqual(expected[index].SourceObject, actual[index].SourceObject);
        }
    }
}
