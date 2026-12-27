using System.Buffers.Binary;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Decodes a source object from the native OHMO byte layout.</summary>
internal static class NativeObjectReader
{
    public static Result<SourceObject> Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < ObjectFormatConstants.Magic.Length + ObjectFormatConstants.ChecksumSize)
        {
            return Result<SourceObject>.Failure(ObjectFormatErrors.Truncated());
        }

        if (!data[..ObjectFormatConstants.Magic.Length].SequenceEqual(ObjectFormatConstants.Magic))
        {
            return Result<SourceObject>.Failure(ObjectFormatErrors.BadMagic());
        }

        var body = data[..^ObjectFormatConstants.ChecksumSize];
        var storedChecksum = BinaryPrimitives.ReadUInt32LittleEndian(data[^ObjectFormatConstants.ChecksumSize..]);
        if (Crc32.Compute(body) != storedChecksum)
        {
            return Result<SourceObject>.Failure(ObjectFormatErrors.CrcMismatch());
        }

        var header = ReadHeader(body, out var sectionsBody);
        if (header.IsFailure)
        {
            return Result<SourceObject>.Failure(header.Error);
        }

        var sections = WalkSections(sectionsBody);
        if (sections.IsFailure)
        {
            return Result<SourceObject>.Failure(sections.Error);
        }

        if (!CheckCreditFlag(sections.Value, header.Value.Flags))
        {
            return Result<SourceObject>.Failure(ObjectFormatErrors.BadFlags());
        }

        return BuildSourceObject(header.Value, sections.Value, sectionsBody);
    }

    private static Result<Header> ReadHeader(ReadOnlySpan<byte> body, out ReadOnlySpan<byte> sectionsBody)
    {
        sectionsBody = default;
        var reader = new ObjectFormatReader(body);
        if (!reader.TryReadBytes(ObjectFormatConstants.Magic.Length, out _)
            || !reader.TryReadUInt16(out var version)
            || !reader.TryReadUInt16(out var flags)
            || !reader.TryReadLengthPrefixedBytes(out var cpuIdBytes)
            || !reader.TryReadLengthPrefixedBytes(out var dialectIdBytes))
        {
            return Result<Header>.Failure(ObjectFormatErrors.Truncated());
        }

        if (version != ObjectFormatConstants.FormatVersion)
        {
            return Result<Header>.Failure(ObjectFormatErrors.BadVersion(version));
        }

        if ((flags & ObjectFormatConstants.FlagsReservedMask) != 0)
        {
            return Result<Header>.Failure(ObjectFormatErrors.BadFlags());
        }

        if (!ObjectFormatReader.TryDecodeUtf8(cpuIdBytes, out var cpuId)
            || !ObjectFormatReader.TryDecodeUtf8(dialectIdBytes, out var dialectId))
        {
            return Result<Header>.Failure(ObjectFormatErrors.BadString());
        }

        sectionsBody = body[reader.Position..];
        return Result<Header>.Success(new Header(cpuId, dialectId, flags));
    }

    private static Result<List<Section>> WalkSections(ReadOnlySpan<byte> sectionsBody)
    {
        var sections = new List<Section>();
        var seenKinds = new HashSet<ushort>();
        var reader = new ObjectFormatReader(sectionsBody);

        while (reader.Remaining > 0)
        {
            if (!reader.TryReadUInt16(out var kind) || !reader.TryReadUInt32(out var length))
            {
                return Result<List<Section>>.Failure(ObjectFormatErrors.Truncated());
            }

            if (length > reader.Remaining)
            {
                return Result<List<Section>>.Failure(ObjectFormatErrors.Truncated());
            }

            var payloadOffset = reader.Position;
            if (!reader.TryReadBytes((int)length, out _))
            {
                return Result<List<Section>>.Failure(ObjectFormatErrors.Truncated());
            }

            if (!IsKnownKind(kind))
            {
                continue;
            }

            if (!seenKinds.Add(kind))
            {
                return Result<List<Section>>.Failure(ObjectFormatErrors.DuplicateSection(kind));
            }

            sections.Add(new Section(kind, payloadOffset, (int)length));
        }

        return Result<List<Section>>.Success(sections);
    }

    private static bool CheckCreditFlag(List<Section> sections, ushort flags)
    {
        var present = sections.Exists(section => section.Kind == ObjectFormatConstants.SectionCredit);
        var flagSet = (flags & ObjectFormatConstants.FlagsCreditIncluded) != 0;
        return flagSet == present;
    }

    private static Result<SourceObject> BuildSourceObject(
        Header header,
        List<Section> sections,
        ReadOnlySpan<byte> sectionsBody)
    {
        var mode = AssemblyMode.Traditional;
        var numeric = new List<string>();
        var expressions = new Dictionary<string, string>(StringComparer.Ordinal);
        if (HasSection(sections, ObjectFormatConstants.SectionMode))
        {
            var reader = new ObjectFormatReader(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionMode));
            if (!reader.TryReadByte(out var stamp) || !Enum.IsDefined((AssemblyMode)stamp))
                return Result<SourceObject>.Failure(ObjectFormatErrors.BadValue("assembly mode"));
            mode = (AssemblyMode)stamp;
            while (reader.Remaining > 0)
            {
                if (!reader.TryReadLengthPrefixedBytes(out var key)
                    || !reader.TryReadLengthPrefixedBytes(out var formula)
                    || !ObjectFormatReader.TryDecodeUtf8(key, out var name)
                    || !ObjectFormatReader.TryDecodeUtf8(formula, out var expression)
                    || string.IsNullOrWhiteSpace(expression))
                    return Result<SourceObject>.Failure(ObjectFormatErrors.BadValue("segment expression"));
                if (name.Length == 0) numeric.Add(expression);
                else if (!expressions.TryAdd(name, expression))
                    return Result<SourceObject>.Failure(ObjectFormatErrors.BadValue("duplicate public expression"));
            }
        }

        var strings = DecodeStrings(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionStrings));
        if (strings.IsFailure)
        {
            return Result<SourceObject>.Failure(strings.Error);
        }

        var credits = DecodeCredit(
            FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionCredit),
            HasSection(sections, ObjectFormatConstants.SectionCredit));
        if (credits.IsFailure)
        {
            return Result<SourceObject>.Failure(credits.Error);
        }

        var segments = DecodeSegments(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionSegments));
        if (segments.IsFailure)
        {
            return Result<SourceObject>.Failure(segments.Error);
        }

        var symbols = DecodeSymbols(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionSymbols));
        if (symbols.IsFailure)
        {
            return Result<SourceObject>.Failure(symbols.Error);
        }

        var externs = DecodeExterns(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionExterns));
        if (externs.IsFailure)
        {
            return Result<SourceObject>.Failure(externs.Error);
        }

        var fixups = DecodeFixups(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionFixups));
        if (fixups.IsFailure)
        {
            return Result<SourceObject>.Failure(fixups.Error);
        }

        var sourceMap = DecodeSourceMap(FindPayload(sections, sectionsBody, ObjectFormatConstants.SectionSourceMap));
        if (sourceMap.IsFailure)
        {
            return Result<SourceObject>.Failure(sourceMap.Error);
        }

        var validated = ValidateRanges(segments.Value, symbols.Value, externs.Value, fixups.Value, sourceMap.Value, strings.Value);
        if (validated.IsFailure)
        {
            return Result<SourceObject>.Failure(validated.Error);
        }

        try
        {
            return Result<SourceObject>.Success(Construct(
                header, credits.Value, segments.Value, symbols.Value,
                externs.Value, fixups.Value, sourceMap.Value, strings.Value, mode, expressions, numeric));
        }
        catch (ArgumentException exception)
        {
            return Result<SourceObject>.Failure(ObjectFormatErrors.InvalidModel(exception.Message));
        }
    }

    private static ReadOnlySpan<byte> FindPayload(
        List<Section> sections,
        ReadOnlySpan<byte> sectionsBody,
        ushort kind)
    {
        foreach (var section in sections)
        {
            if (section.Kind == kind)
            {
                return sectionsBody.Slice(section.PayloadOffset, section.PayloadLength);
            }
        }

        return ReadOnlySpan<byte>.Empty;
    }

    private static bool HasSection(List<Section> sections, ushort kind)
    {
        foreach (var section in sections)
        {
            if (section.Kind == kind)
            {
                return true;
            }
        }

        return false;
    }

    private static Result<string[]> DecodeStrings(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return Result<string[]>.Success(Array.Empty<string>());
        }

        var reader = new ObjectFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<string[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionStrings));
        }

        var names = new List<string>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!reader.TryReadLengthPrefixedBytes(out var nameBytes))
            {
                return Result<string[]>.Failure(
                    ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionStrings));
            }

            if (!ObjectFormatReader.TryDecodeUtf8(nameBytes, out var name))
            {
                return Result<string[]>.Failure(ObjectFormatErrors.BadString());
            }

            names.Add(name);
        }

        if (reader.Remaining != 0)
        {
            return Result<string[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionStrings));
        }

        return Result<string[]>.Success(names.ToArray());
    }

    private static Result<string> DecodeCredit(ReadOnlySpan<byte> payload, bool present)
    {
        if (!present)
        {
            return Result<string>.Success(ObjectFormatConstants.FixedCredits);
        }

        if (!ObjectFormatReader.TryDecodeUtf8(payload, out var credits))
        {
            return Result<string>.Failure(ObjectFormatErrors.BadString());
        }

        return Result<string>.Success(credits);
    }

    private static Result<DecodedSegment[]> DecodeSegments(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return Result<DecodedSegment[]>.Success(Array.Empty<DecodedSegment>());
        }

        var reader = new ObjectFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<DecodedSegment[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
        }

        var segments = new List<DecodedSegment>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadString(ref reader, out var id, out var badId)
                || !reader.TryReadByte(out var placementKind))
            {
                return Result<DecodedSegment[]>.Failure(badId
                    ? ObjectFormatErrors.BadString()
                    : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
            }

            uint address = 0;
            string? group = null;
            string? entry = null;
            uint alignment = 0;
            switch (placementKind)
            {
                case ObjectFormatConstants.PlacementUnassigned:
                    break;
                case ObjectFormatConstants.PlacementAbsolute:
                    if (!reader.TryReadUInt32(out address))
                    {
                        return Result<DecodedSegment[]>.Failure(
                            ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
                    }

                    break;
                case ObjectFormatConstants.PlacementNamespace:
                    if (!TryReadString(ref reader, out group, out var invalidName))
                    {
                        return Result<DecodedSegment[]>.Failure(invalidName
                            ? ObjectFormatErrors.BadString()
                            : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
                    }

                    break;
                case ObjectFormatConstants.PlacementRelocatable:
                    var badGroup = false;
                    var badEntry = false;
                    if (!TryReadString(ref reader, out group, out badGroup)
                        || !TryReadString(ref reader, out entry, out badEntry)
                        || !reader.TryReadUInt32(out alignment))
                    {
                        return Result<DecodedSegment[]>.Failure(badGroup || badEntry
                            ? ObjectFormatErrors.BadString()
                            : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
                    }

                    break;
                default:
                    return Result<DecodedSegment[]>.Failure(
                        ObjectFormatErrors.BadValue($"segment placement kind {placementKind}"));
            }

            if (!reader.TryReadLengthPrefixedBytes(out var bytes))
            {
                return Result<DecodedSegment[]>.Failure(
                    ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
            }

            segments.Add(new DecodedSegment(id, placementKind, address, group, entry, alignment, bytes.ToArray()));
        }

        if (reader.Remaining != 0)
        {
            return Result<DecodedSegment[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSegments));
        }

        return Result<DecodedSegment[]>.Success(segments.ToArray());
    }

    private static Result<DecodedSymbol[]> DecodeSymbols(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return Result<DecodedSymbol[]>.Success(Array.Empty<DecodedSymbol>());
        }

        var reader = new ObjectFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<DecodedSymbol[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSymbols));
        }

        var symbols = new List<DecodedSymbol>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadString(ref reader, out var name, out var badName) || !reader.TryReadByte(out var kind))
            {
                return Result<DecodedSymbol[]>.Failure(badName
                    ? ObjectFormatErrors.BadString()
                    : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSymbols));
            }

            long absolute = 0;
            string segmentId = string.Empty;
            uint offset = 0;
            switch (kind)
            {
                case ObjectFormatConstants.SymbolAbsolute:
                    if (!reader.TryReadInt64(out absolute))
                    {
                        return Result<DecodedSymbol[]>.Failure(
                            ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSymbols));
                    }

                    break;
                case ObjectFormatConstants.SymbolInSegment:
                    if (!TryReadString(ref reader, out segmentId, out var badSegmentId) || !reader.TryReadUInt32(out offset))
                    {
                        return Result<DecodedSymbol[]>.Failure(badSegmentId
                            ? ObjectFormatErrors.BadString()
                            : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSymbols));
                    }

                    break;
                default:
                    return Result<DecodedSymbol[]>.Failure(
                        ObjectFormatErrors.BadValue($"symbol value kind {kind}"));
            }

            symbols.Add(new DecodedSymbol(name, kind, absolute, segmentId, offset));
        }

        if (reader.Remaining != 0)
        {
            return Result<DecodedSymbol[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSymbols));
        }

        return Result<DecodedSymbol[]>.Success(symbols.ToArray());
    }

    private static Result<DecodedExtern[]> DecodeExterns(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return Result<DecodedExtern[]>.Success(Array.Empty<DecodedExtern>());
        }

        var reader = new ObjectFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<DecodedExtern[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionExterns));
        }

        var externs = new List<DecodedExtern>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadString(ref reader, out var name, out var badName) || !reader.TryReadUInt32(out var siteCount))
            {
                return Result<DecodedExtern[]>.Failure(badName
                    ? ObjectFormatErrors.BadString()
                    : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionExterns));
            }

            var sites = new List<DecodedPosition>();
            for (var sitesRemaining = siteCount; sitesRemaining > 0; sitesRemaining--)
            {
                if (!TryReadPosition(ref reader, out var site, out var badSite))
                {
                    return Result<DecodedExtern[]>.Failure(badSite
                        ? ObjectFormatErrors.BadString()
                        : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionExterns));
                }

                sites.Add(site);
            }

            externs.Add(new DecodedExtern(name, sites.ToArray()));
        }

        if (reader.Remaining != 0)
        {
            return Result<DecodedExtern[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionExterns));
        }

        return Result<DecodedExtern[]>.Success(externs.ToArray());
    }

    private static Result<DecodedFixup[]> DecodeFixups(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return Result<DecodedFixup[]>.Success(Array.Empty<DecodedFixup>());
        }

        var reader = new ObjectFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<DecodedFixup[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionFixups));
        }

        var fixups = new List<DecodedFixup>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            var badPosition = false;
            var badExpression = false;
            if (!TryReadPosition(ref reader, out var position, out badPosition)
                || !reader.TryReadByte(out var width)
                || !reader.TryReadByte(out var kind)
                || !TryReadString(ref reader, out var expression, out badExpression))
            {
                return Result<DecodedFixup[]>.Failure(badPosition || badExpression
                    ? ObjectFormatErrors.BadString()
                    : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionFixups));
            }

            if (width is not 8 and not 16)
            {
                return Result<DecodedFixup[]>.Failure(
                    ObjectFormatErrors.BadValue($"fixup width {width}"));
            }

            if (kind is not ObjectFormatConstants.FixupAbsolute and not ObjectFormatConstants.FixupRelative)
            {
                return Result<DecodedFixup[]>.Failure(
                    ObjectFormatErrors.BadValue($"fixup kind {kind}"));
            }

            fixups.Add(new DecodedFixup(position, width, kind, expression));
        }

        if (reader.Remaining != 0)
        {
            return Result<DecodedFixup[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionFixups));
        }

        return Result<DecodedFixup[]>.Success(fixups.ToArray());
    }

    private static Result<DecodedSourceMapEntry[]> DecodeSourceMap(ReadOnlySpan<byte> payload)
    {
        if (payload.IsEmpty)
        {
            return Result<DecodedSourceMapEntry[]>.Success(Array.Empty<DecodedSourceMapEntry>());
        }

        var reader = new ObjectFormatReader(payload);
        if (!reader.TryReadUInt32(out var count))
        {
            return Result<DecodedSourceMapEntry[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSourceMap));
        }

        var entries = new List<DecodedSourceMapEntry>();
        for (var remaining = count; remaining > 0; remaining--)
        {
            if (!TryReadPosition(ref reader, out var position, out var badPosition)
                || !reader.TryReadUInt32(out var stringId)
                || !reader.TryReadUInt32(out var line)
                || !reader.TryReadUInt32(out var column))
            {
                return Result<DecodedSourceMapEntry[]>.Failure(badPosition
                    ? ObjectFormatErrors.BadString()
                    : ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSourceMap));
            }

            entries.Add(new DecodedSourceMapEntry(position, stringId, line, column));
        }

        if (reader.Remaining != 0)
        {
            return Result<DecodedSourceMapEntry[]>.Failure(
                ObjectFormatErrors.BadSectionLength(ObjectFormatConstants.SectionSourceMap));
        }

        return Result<DecodedSourceMapEntry[]>.Success(entries.ToArray());
    }

    private static bool TryReadString(ref ObjectFormatReader reader, out string value, out bool badEncoding)
    {
        value = string.Empty;
        badEncoding = false;
        if (!reader.TryReadLengthPrefixedBytes(out var bytes))
        {
            return false;
        }

        if (!ObjectFormatReader.TryDecodeUtf8(bytes, out value))
        {
            badEncoding = true;
            return false;
        }

        return true;
    }

    private static bool TryReadPosition(
        ref ObjectFormatReader reader,
        out DecodedPosition position,
        out bool badEncoding)
    {
        position = new DecodedPosition(string.Empty, 0);
        if (!TryReadString(ref reader, out var segmentId, out badEncoding)
            || !reader.TryReadUInt32(out var offset))
        {
            return false;
        }

        position = new DecodedPosition(segmentId, offset);
        return true;
    }

    private static Result<bool> ValidateRanges(
        DecodedSegment[] segments,
        DecodedSymbol[] symbols,
        DecodedExtern[] externs,
        DecodedFixup[] fixups,
        DecodedSourceMapEntry[] sourceMap,
        string[] strings)
    {
        foreach (var segment in segments)
        {
            if (segment.PlacementKind == ObjectFormatConstants.PlacementAbsolute
                && segment.Address > ushort.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"absolute address {segment.Address}"));
            }

            if (segment.PlacementKind == ObjectFormatConstants.PlacementRelocatable
                && segment.Alignment > int.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"relocation alignment {segment.Alignment}"));
            }
        }

        foreach (var symbol in symbols)
        {
            if (symbol.Kind == ObjectFormatConstants.SymbolInSegment
                && symbol.Offset > int.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"symbol offset {symbol.Offset}"));
            }
        }

        foreach (var external in externs)
        {
            foreach (var site in external.Sites)
            {
                if (site.Offset > int.MaxValue)
                {
                    return Result<bool>.Failure(
                        ObjectFormatErrors.BadValue($"external use-site offset {site.Offset}"));
                }
            }
        }

        foreach (var fixup in fixups)
        {
            if (fixup.Position.Offset > int.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"fixup offset {fixup.Position.Offset}"));
            }
        }

        foreach (var entry in sourceMap)
        {
            if (entry.Position.Offset > int.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"source-map offset {entry.Position.Offset}"));
            }

            if (entry.StringId >= (uint)strings.Length)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"string table index {entry.StringId}"));
            }

            if (entry.Line is 0 or > int.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"source line {entry.Line}"));
            }

            if (entry.Column is 0 or > int.MaxValue)
            {
                return Result<bool>.Failure(
                    ObjectFormatErrors.BadValue($"source column {entry.Column}"));
            }
        }

        return Result<bool>.Success(true);
    }

    private static SourceObject Construct(
        Header header,
        string credits,
        DecodedSegment[] segments,
        DecodedSymbol[] symbols,
        DecodedExtern[] externs,
        DecodedFixup[] fixups,
        DecodedSourceMapEntry[] sourceMap,
        string[] strings,
        AssemblyMode mode,
        Dictionary<string, string> expressions, List<string> numeric)
    {
        var metadata = new SourceObjectMetadata(
            header.CpuId,
            header.DialectId,
            ObjectFormatConstants.DefaultDialectVersion,
            ObjectFormatConstants.DefaultGeneratorVersion,
            credits);

        var builtSegments = new Segment[segments.Length];
        for (var index = 0; index < segments.Length; index++)
        {
            builtSegments[index] = new Segment(
                new SegmentId(segments[index].Id),
                MakePlacement(segments[index]),
                segments[index].Bytes);
        }

        var builtSymbols = new PublicSymbol[symbols.Length];
        for (var index = 0; index < symbols.Length; index++)
        {
            builtSymbols[index] = new PublicSymbol(symbols[index].Name, MakeSymbolValue(symbols[index]));
        }

        var builtExterns = new ExternalReference[externs.Length];
        for (var index = 0; index < externs.Length; index++)
        {
            builtExterns[index] = new ExternalReference(
                externs[index].Name,
                externs[index].Sites.Select(site => MakePosition(site)));
        }

        var builtFixups = new Fixup[fixups.Length];
        for (var index = 0; index < fixups.Length; index++)
        {
            builtFixups[index] = new Fixup(
                MakePosition(fixups[index].Position),
                fixups[index].Width == 8 ? FixupWidth.Bits8 : FixupWidth.Bits16,
                fixups[index].Kind == ObjectFormatConstants.FixupAbsolute ? FixupKind.Absolute : FixupKind.Relative,
                fixups[index].Expression);
        }

        var builtSourceMap = new SourceMapEntry[sourceMap.Length];
        for (var index = 0; index < sourceMap.Length; index++)
        {
            builtSourceMap[index] = new SourceMapEntry(
                MakePosition(sourceMap[index].Position),
                new SourceLocation(
                    strings[sourceMap[index].StringId],
                    (int)sourceMap[index].Line,
                    (int)sourceMap[index].Column));
        }

        return new SourceObject(metadata, builtSegments, builtSymbols, builtExterns, builtFixups, builtSourceMap, mode, expressions, numeric);
    }

    private static SegmentPlacement MakePlacement(DecodedSegment segment) =>
        segment.PlacementKind switch
        {
            ObjectFormatConstants.PlacementUnassigned => SegmentPlacement.Unassigned,
            ObjectFormatConstants.PlacementAbsolute => SegmentPlacement.AtAddress(new Address((ushort)segment.Address)),
            ObjectFormatConstants.PlacementNamespace => SegmentPlacement.ForNamespace(segment.Group!),
            ObjectFormatConstants.PlacementRelocatable => SegmentPlacement.Relocatable(
                segment.Group!, segment.Entry!, (int)segment.Alignment),
            _ => throw new ArgumentOutOfRangeException(nameof(segment)),
        };

    private static SymbolValue MakeSymbolValue(DecodedSymbol symbol) =>
        symbol.Kind switch
        {
            ObjectFormatConstants.SymbolAbsolute => new SymbolValue.Absolute(symbol.Absolute),
            ObjectFormatConstants.SymbolInSegment => new SymbolValue.InSegment(
                new SegmentPosition(new SegmentId(symbol.SegmentId), (int)symbol.Offset)),
            _ => throw new ArgumentOutOfRangeException(nameof(symbol)),
        };

    private static SegmentPosition MakePosition(DecodedPosition position) =>
        new(new SegmentId(position.SegmentId), (int)position.Offset);

    private static bool IsKnownKind(ushort kind) =>
        kind is ObjectFormatConstants.SectionCredit
            or ObjectFormatConstants.SectionSegments
            or ObjectFormatConstants.SectionSymbols
            or ObjectFormatConstants.SectionExterns
            or ObjectFormatConstants.SectionFixups
            or ObjectFormatConstants.SectionSourceMap
            or ObjectFormatConstants.SectionStrings
            or ObjectFormatConstants.SectionMode;

    private sealed record Header(string CpuId, string DialectId, ushort Flags);

    private sealed record Section(ushort Kind, int PayloadOffset, int PayloadLength);

    private sealed record DecodedSegment(
        string Id,
        byte PlacementKind,
        uint Address,
        string? Group,
        string? Entry,
        uint Alignment,
        byte[] Bytes);

    private sealed record DecodedSymbol(string Name, byte Kind, long Absolute, string SegmentId, uint Offset);

    private sealed record DecodedPosition(string SegmentId, uint Offset);

    private sealed record DecodedExtern(string Name, DecodedPosition[] Sites);

    private sealed record DecodedFixup(DecodedPosition Position, byte Width, byte Kind, string Expression);

    private sealed record DecodedSourceMapEntry(DecodedPosition Position, uint StringId, uint Line, uint Column);
}
