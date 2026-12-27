using System.Text;
using OhmKitten.Common.Domain;
using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Serializes a source object to the native OHMO byte layout.</summary>
internal static class NativeObjectWriter
{
    public static byte[] Write(SourceObject sourceObject)
    {
        ArgumentNullException.ThrowIfNull(sourceObject);

        var strings = CollectStrings(sourceObject);
        var output = new ObjectFormatWriter();

        output.WriteBytes(ObjectFormatConstants.Magic);
        output.WriteUInt16(ObjectFormatConstants.FormatVersion);
        output.WriteUInt16(ObjectFormatConstants.FlagsCreditIncluded);
        output.WriteString(sourceObject.Metadata.CpuId);
        output.WriteString(sourceObject.Metadata.DialectId);

        WriteCredit(output, sourceObject.Metadata.Credits);
        WriteSegments(output, sourceObject.Segments);
        WriteSymbols(output, sourceObject.PublicSymbols);
        WriteExterns(output, sourceObject.ExternalReferences);
        WriteFixups(output, sourceObject.Fixups);
        WriteSourceMap(output, sourceObject.SourceMap, strings);
        WriteStrings(output, strings.Names);

        // Absence is the Traditional stamp in legacy and minimal objects.
        if (sourceObject.Mode != AssemblyMode.Traditional
            || sourceObject.PublicExpressions.Count != 0 || sourceObject.NumericExpressions.Count != 0)
            WriteMode(output, sourceObject);

        var body = output.ToArray();
        output.WriteUInt32(Crc32.Compute(body));
        return output.ToArray();
    }

    private static void WriteMode(ObjectFormatWriter output, SourceObject sourceObject)
    {
        var attributes = new ObjectFormatWriter();
        attributes.WriteByte((byte)sourceObject.Mode);
        foreach (var expression in sourceObject.NumericExpressions)
        {
            // Empty names designate numeric uses, never public symbols.
            attributes.WriteString(string.Empty);
            attributes.WriteString(expression);
        }
        foreach (var (name, expression) in sourceObject.PublicExpressions)
        {
            attributes.WriteString(name);
            attributes.WriteString(expression);
        }
        WriteSection(output, ObjectFormatConstants.SectionMode, attributes.ToArray());
    }

    private static void WriteCredit(ObjectFormatWriter output, string credits)
    {
        var payload = Encoding.UTF8.GetBytes(credits);
        WriteSection(output, ObjectFormatConstants.SectionCredit, payload);
    }

    private static void WriteSegments(ObjectFormatWriter output, IReadOnlyList<Segment> segments)
    {
        if (segments.Count == 0)
        {
            return;
        }

        var payload = new ObjectFormatWriter();
        payload.WriteUInt32((uint)segments.Count);
        foreach (var segment in segments)
        {
            payload.WriteString(segment.Id.Value);
            WritePlacement(payload, segment.Placement);
            payload.WriteLengthPrefixedBytes(segment.Bytes.Span);
        }

        WriteSection(output, ObjectFormatConstants.SectionSegments, payload.ToArray());
    }

    private static void WritePlacement(ObjectFormatWriter payload, SegmentPlacement placement)
    {
        switch (placement.Kind)
        {
            case SegmentPlacementKind.Unassigned:
                payload.WriteByte(ObjectFormatConstants.PlacementUnassigned);
                break;
            case SegmentPlacementKind.Absolute when placement.StartAddress is { } startAddress:
                payload.WriteByte(ObjectFormatConstants.PlacementAbsolute);
                payload.WriteUInt32(startAddress.Value);
                break;
            case SegmentPlacementKind.Relocatable when placement.EntryLabel is null:
                payload.WriteByte(ObjectFormatConstants.PlacementNamespace);
                payload.WriteString(placement.GroupName!);
                break;
            case SegmentPlacementKind.Relocatable:
                payload.WriteByte(ObjectFormatConstants.PlacementRelocatable);
                payload.WriteString(placement.GroupName!);
                payload.WriteString(placement.EntryLabel!);
                payload.WriteUInt32((uint)placement.Alignment!.Value);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(placement));
        }
    }

    private static void WriteSymbols(ObjectFormatWriter output, IReadOnlyList<PublicSymbol> symbols)
    {
        if (symbols.Count == 0)
        {
            return;
        }

        var payload = new ObjectFormatWriter();
        payload.WriteUInt32((uint)symbols.Count);
        foreach (var symbol in symbols)
        {
            payload.WriteString(symbol.Name);
            switch (symbol.Value)
            {
                case SymbolValue.Absolute absolute:
                    payload.WriteByte(ObjectFormatConstants.SymbolAbsolute);
                    payload.WriteInt64(absolute.Value);
                    break;
                case SymbolValue.InSegment inSegment:
                    payload.WriteByte(ObjectFormatConstants.SymbolInSegment);
                    WritePosition(payload, inSegment.Position);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(symbol));
            }
        }

        WriteSection(output, ObjectFormatConstants.SectionSymbols, payload.ToArray());
    }

    private static void WriteExterns(ObjectFormatWriter output, IReadOnlyList<ExternalReference> externs)
    {
        if (externs.Count == 0)
        {
            return;
        }

        var payload = new ObjectFormatWriter();
        payload.WriteUInt32((uint)externs.Count);
        foreach (var external in externs)
        {
            payload.WriteString(external.Name);
            payload.WriteUInt32((uint)external.UseSites.Count);
            foreach (var site in external.UseSites)
            {
                WritePosition(payload, site);
            }
        }

        WriteSection(output, ObjectFormatConstants.SectionExterns, payload.ToArray());
    }

    private static void WriteFixups(ObjectFormatWriter output, IReadOnlyList<Fixup> fixups)
    {
        if (fixups.Count == 0)
        {
            return;
        }

        var payload = new ObjectFormatWriter();
        payload.WriteUInt32((uint)fixups.Count);
        foreach (var fixup in fixups)
        {
            WritePosition(payload, fixup.Position);
            payload.WriteByte(fixup.Width == FixupWidth.Bits8 ? (byte)8 : (byte)16);
            payload.WriteByte(fixup.Kind == FixupKind.Absolute
                ? ObjectFormatConstants.FixupAbsolute
                : ObjectFormatConstants.FixupRelative);
            payload.WriteString(fixup.ExpressionText);
        }

        WriteSection(output, ObjectFormatConstants.SectionFixups, payload.ToArray());
    }

    private static void WriteSourceMap(
        ObjectFormatWriter output,
        IReadOnlyList<SourceMapEntry> sourceMap,
        StringTable strings)
    {
        if (sourceMap.Count == 0)
        {
            return;
        }

        var payload = new ObjectFormatWriter();
        payload.WriteUInt32((uint)sourceMap.Count);
        foreach (var entry in sourceMap)
        {
            WritePosition(payload, entry.Position);
            payload.WriteUInt32((uint)strings.IndexOf(entry.SourceLocation.SourceName));
            payload.WriteUInt32((uint)entry.SourceLocation.Line);
            payload.WriteUInt32((uint)entry.SourceLocation.Column);
        }

        WriteSection(output, ObjectFormatConstants.SectionSourceMap, payload.ToArray());
    }

    private static void WriteStrings(ObjectFormatWriter output, IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return;
        }

        var payload = new ObjectFormatWriter();
        payload.WriteUInt32((uint)names.Count);
        foreach (var name in names)
        {
            payload.WriteString(name);
        }

        WriteSection(output, ObjectFormatConstants.SectionStrings, payload.ToArray());
    }

    private static void WritePosition(ObjectFormatWriter payload, SegmentPosition position)
    {
        payload.WriteString(position.SegmentId.Value);
        payload.WriteUInt32((uint)position.Offset);
    }

    private static void WriteSection(ObjectFormatWriter output, ushort kind, byte[] payload)
    {
        output.WriteUInt16(kind);
        output.WriteUInt32((uint)payload.Length);
        output.WriteBytes(payload);
    }

    private static StringTable CollectStrings(SourceObject sourceObject)
    {
        var ordered = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var entry in sourceObject.SourceMap)
        {
            ordered.Add(entry.SourceLocation.SourceName);
        }

        return new StringTable(ordered.ToArray());
    }

    private sealed class StringTable
    {
        private readonly Dictionary<string, int> _indexes;

        public StringTable(string[] names)
        {
            Names = names;
            _indexes = new Dictionary<string, int>(names.Length, StringComparer.Ordinal);
            for (var index = 0; index < names.Length; index++)
            {
                _indexes[names[index]] = index;
            }
        }

        public IReadOnlyList<string> Names { get; }

        public int IndexOf(string name) => _indexes[name];
    }
}
