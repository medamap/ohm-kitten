using System.Collections.ObjectModel;

namespace OhmKitten.AssemblerCore.Domain;

/// <summary>In-memory source-object model; persistence and serialization belong to ObjectIO.</summary>
public sealed class SourceObject
{
    private readonly ReadOnlyCollection<Segment> _segments;
    private readonly ReadOnlyCollection<PublicSymbol> _publicSymbols;
    private readonly ReadOnlyCollection<ExternalReference> _externalReferences;
    private readonly ReadOnlyCollection<Fixup> _fixups;
    private readonly ReadOnlyCollection<SourceMapEntry> _sourceMap;

    public SourceObject(
        SourceObjectMetadata metadata,
        IEnumerable<Segment> segments,
        IEnumerable<PublicSymbol>? publicSymbols = null,
        IEnumerable<ExternalReference>? externalReferences = null,
        IEnumerable<Fixup>? fixups = null,
        IEnumerable<SourceMapEntry>? sourceMap = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(segments);

        var segmentArray = CopyRequired(segments, nameof(segments));
        var segmentsById = new Dictionary<SegmentId, Segment>();
        foreach (var segment in segmentArray)
        {
            if (!segmentsById.TryAdd(segment.Id, segment))
            {
                throw new ArgumentException("Segment identifiers must be unique within a source object.", nameof(segments));
            }
        }

        var publicSymbolArray = CopyOptional(publicSymbols, nameof(publicSymbols));
        var publicNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var symbol in publicSymbolArray)
        {
            if (!publicNames.Add(symbol.Name))
            {
                throw new ArgumentException("Public symbol names must be unique within a source object.", nameof(publicSymbols));
            }

            if (symbol.Value is SymbolValue.InSegment inSegment)
            {
                ValidatePosition(inSegment.Position, segmentsById, allowEnd: true, nameof(publicSymbols));
            }
        }

        var externalArray = CopyOptional(externalReferences, nameof(externalReferences));
        var externalNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var external in externalArray)
        {
            if (!externalNames.Add(external.Name))
            {
                throw new ArgumentException("External symbol names must be unique within a source object.", nameof(externalReferences));
            }

            foreach (var useSite in external.UseSites)
            {
                ValidatePosition(useSite, segmentsById, allowEnd: false, nameof(externalReferences));
            }
        }

        var fixupArray = CopyOptional(fixups, nameof(fixups));
        foreach (var fixup in fixupArray)
        {
            var segment = ValidatePosition(fixup.Position, segmentsById, allowEnd: false, nameof(fixups));
            if ((long)fixup.Position.Offset + fixup.WidthInBytes > segment.Length)
            {
                throw new ArgumentException("A fixup must fit entirely within its segment bytes.", nameof(fixups));
            }
        }

        var sourceMapArray = CopyOptional(sourceMap, nameof(sourceMap));
        var mappedPositions = new HashSet<SegmentPosition>();
        foreach (var entry in sourceMapArray)
        {
            ValidatePosition(entry.Position, segmentsById, allowEnd: false, nameof(sourceMap));
            if (!mappedPositions.Add(entry.Position))
            {
                throw new ArgumentException("Each segment byte can have at most one source-map entry.", nameof(sourceMap));
            }
        }

        Metadata = metadata;
        _segments = Array.AsReadOnly(segmentArray);
        _publicSymbols = Array.AsReadOnly(publicSymbolArray);
        _externalReferences = Array.AsReadOnly(externalArray);
        _fixups = Array.AsReadOnly(fixupArray);
        _sourceMap = Array.AsReadOnly(sourceMapArray);
    }

    public SourceObjectMetadata Metadata { get; }

    public IReadOnlyList<Segment> Segments => _segments;

    public IReadOnlyList<PublicSymbol> PublicSymbols => _publicSymbols;

    public IReadOnlyList<ExternalReference> ExternalReferences => _externalReferences;

    public IReadOnlyList<Fixup> Fixups => _fixups;

    public IReadOnlyList<SourceMapEntry> SourceMap => _sourceMap;

    private static T[] CopyRequired<T>(IEnumerable<T> values, string parameterName)
        where T : class
    {
        var copy = values.ToArray();
        if (copy.Any(value => value is null))
        {
            throw new ArgumentException("Domain collections must not contain null items.", parameterName);
        }

        return copy;
    }

    private static T[] CopyOptional<T>(IEnumerable<T>? values, string parameterName)
        where T : class
    {
        if (values is null)
        {
            return Array.Empty<T>();
        }

        return CopyRequired(values, parameterName);
    }

    private static Segment ValidatePosition(
        SegmentPosition position,
        IReadOnlyDictionary<SegmentId, Segment> segmentsById,
        bool allowEnd,
        string parameterName)
    {
        if (!position.IsValid)
        {
            throw new ArgumentException("A domain reference must contain a valid segment position.", parameterName);
        }

        if (!segmentsById.TryGetValue(position.SegmentId, out var segment))
        {
            throw new ArgumentException("A domain reference points to a segment not owned by this source object.", parameterName);
        }

        var maximumOffset = allowEnd ? segment.Length : segment.Length - 1;
        if (position.Offset > maximumOffset)
        {
            throw new ArgumentException("A domain reference points outside the segment bytes.", parameterName);
        }

        return segment;
    }
}
