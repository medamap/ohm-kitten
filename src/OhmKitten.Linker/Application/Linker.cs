using System.Globalization;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;

namespace OhmKitten.Linker.Application;

/// <summary>Places source objects, matches externals, finalizes fixups, and splits at gaps.</summary>
/// <remarks>
/// Failure precedence is fixed so the first reported error is deterministic:
/// input, link order, placement (base, conflict, overflow), overlap, duplicate
/// exports, unresolved externals, unresolved or out-of-range fixups, entry.
/// </remarks>
public sealed partial class Linker : ILinker
{
    private const long AddressSpaceSize = 65536;
    private const string RelocatableLocationMarkerPrefix = "..__LLOC_";

    private readonly IFixupExpressionEvaluator _evaluator;

    public Linker(IFixupExpressionEvaluator evaluator)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        _evaluator = evaluator;
    }

    public Result<LinkedOutput> Link(IReadOnlyList<NamedSourceObject> objects, LinkRequest request)
    {
        ArgumentNullException.ThrowIfNull(objects);
        ArgumentNullException.ThrowIfNull(request);

        if (objects.Any(item => item is null))
        {
            throw new ArgumentException("Link inputs must not contain null items.", nameof(objects));
        }

        if (objects.Count == 0)
        {
            return Result<LinkedOutput>.Failure(LinkErrors.NoInput());
        }

        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in objects)
        {
            if (!seenNames.Add(item.SourceName))
            {
                return Result<LinkedOutput>.Failure(LinkErrors.DuplicateSource(item.SourceName));
            }
        }

        var order = ResolveOrder(objects, request);
        if (order.IsFailure)
        {
            return Result<LinkedOutput>.Failure(order.Error);
        }

        var plan = PlaceSegments(order.Value, request);
        if (plan.IsFailure)
        {
            return Result<LinkedOutput>.Failure(plan.Error);
        }

        var placed = plan.Value;
        var overlap = FindOverlap(placed);
        if (overlap.HasValue)
        {
            return Result<LinkedOutput>.Failure(overlap.Value);
        }

        var startsBySegment = new Dictionary<Segment, long>();
        foreach (var segment in placed)
        {
            startsBySegment[segment.Segment] = segment.Start;
        }

        var symbols = CollectExports(order.Value, startsBySegment);
        if (symbols.IsFailure)
        {
            return Result<LinkedOutput>.Failure(symbols.Error);
        }

        var exports = symbols.Value;
        var judgment = CheckSegmentUses(order.Value, request, startsBySegment, exports);
        if (judgment.HasValue) return Result<LinkedOutput>.Failure(judgment.Value);

        var unresolved = FindUnresolvedExtern(order.Value, exports);
        if (unresolved.HasValue)
        {
            return Result<LinkedOutput>.Failure(unresolved.Value);
        }

        var patched = ApplyFixups(order.Value, startsBySegment, exports);
        if (patched.IsFailure)
        {
            return Result<LinkedOutput>.Failure(patched.Error);
        }

        var entry = ResolveEntry(request, exports);
        if (entry.IsFailure)
        {
            return Result<LinkedOutput>.Failure(entry.Error);
        }

        return Result<LinkedOutput>.Success(new LinkedOutput(SplitImages(placed, patched.Value), exports, entry.Value));
    }

    private static Result<IReadOnlyList<NamedSourceObject>> ResolveOrder(
        IReadOnlyList<NamedSourceObject> objects,
        LinkRequest request)
    {
        var byName = new Dictionary<string, NamedSourceObject>(StringComparer.Ordinal);
        foreach (var item in objects)
        {
            byName[item.SourceName] = item;
        }

        var ordered = new List<NamedSourceObject>(objects.Count);
        var taken = new HashSet<string>(StringComparer.Ordinal);

        if (request.Mode == LinkPlacementMode.SingleOrgBase)
        {
            var first = request.FirstSourceName!;
            if (!byName.TryGetValue(first, out var firstObject))
            {
                return Result<IReadOnlyList<NamedSourceObject>>.Failure(
                    LinkErrors.BadOrder($"first source '{first}' is not linked"));
            }

            ordered.Add(firstObject);
            taken.Add(first);
        }

        foreach (var name in request.ConcatenationOrder)
        {
            if (!taken.Add(name))
            {
                return Result<IReadOnlyList<NamedSourceObject>>.Failure(
                    LinkErrors.BadOrder($"source '{name}' is listed more than once"));
            }

            if (!byName.TryGetValue(name, out var named))
            {
                return Result<IReadOnlyList<NamedSourceObject>>.Failure(
                    LinkErrors.BadOrder($"source '{name}' is not linked"));
            }

            ordered.Add(named);
        }

        foreach (var item in objects)
        {
            if (taken.Add(item.SourceName))
            {
                ordered.Add(item);
            }
        }

        return Result<IReadOnlyList<NamedSourceObject>>.Success(ordered);
    }

    private static Result<IReadOnlyList<PlacedSegment>> PlaceSegments(
        IReadOnlyList<NamedSourceObject> ordered,
        LinkRequest request)
    {
        var mode = request.Mode;
        var placed = new List<PlacedSegment>();
        switch (mode)
        {
            case LinkPlacementMode.IgnoreSingleOrg:
            case LinkPlacementMode.IgnoreAllOrg:
                return PlaceFloating(ordered, request, 0, placed, exactFirstAbsolutes: false);

            case LinkPlacementMode.SingleOrgBase:
                return PlaceBased(ordered, request, placed);

            case LinkPlacementMode.RespectAllOrg:
                return PlaceRespecting(ordered, request, placed);

            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown link placement mode.");
        }
    }

    private static Result<IReadOnlyList<PlacedSegment>> PlaceFloating(
        IReadOnlyList<NamedSourceObject> ordered,
        LinkRequest request,
        long cursor,
        List<PlacedSegment> placed,
        bool exactFirstAbsolutes)
    {
        var groups = PlaceFloatingGroups(ordered, request, placed, cursor, out cursor);
        if (groups.IsFailure)
        {
            return groups;
        }

        for (var linkOrder = 0; linkOrder < ordered.Count; linkOrder++)
        {
            var owner = ordered[linkOrder];
            var segments = owner.SourceObject.Segments;
            for (var segmentIndex = 0; segmentIndex < segments.Count; segmentIndex++)
            {
                var segment = segments[segmentIndex];
                if (segment.Placement.Kind == SegmentPlacementKind.Relocatable)
                {
                    continue;
                }

                if (exactFirstAbsolutes && linkOrder == 0 && segment.Placement.Kind == SegmentPlacementKind.Absolute)
                {
                    continue;
                }

                var put = Put(placed, owner, linkOrder, segmentIndex, segment, cursor);
                if (put.HasValue)
                {
                    return Result<IReadOnlyList<PlacedSegment>>.Failure(put.Value);
                }

                cursor += segment.Length;
            }
        }

        return Result<IReadOnlyList<PlacedSegment>>.Success(placed);
    }

    private static Result<IReadOnlyList<PlacedSegment>> PlaceBased(
        IReadOnlyList<NamedSourceObject> ordered,
        LinkRequest request,
        List<PlacedSegment> placed)
    {
        var first = ordered[0];
        var firstSegments = first.SourceObject.Segments;
        var baseSeen = false;
        var cursor = 0L;

        for (var segmentIndex = 0; segmentIndex < firstSegments.Count; segmentIndex++)
        {
            var segment = firstSegments[segmentIndex];
            if (segment.Placement is { Kind: SegmentPlacementKind.Absolute, StartAddress: { } start })
            {
                baseSeen = true;
                var exact = start.Value;
                var put = Put(placed, first, 0, segmentIndex, segment, exact);
                if (put.HasValue)
                {
                    return Result<IReadOnlyList<PlacedSegment>>.Failure(put.Value);
                }

                var end = (long)exact + segment.Length;
                if (end > cursor)
                {
                    cursor = end;
                }
            }
        }

        if (!baseSeen)
        {
            return Result<IReadOnlyList<PlacedSegment>>.Failure(LinkErrors.NoBase(first.SourceName));
        }

        return PlaceFloating(ordered, request, cursor, placed, exactFirstAbsolutes: true);
    }

    private static Result<IReadOnlyList<PlacedSegment>> PlaceRespecting(
        IReadOnlyList<NamedSourceObject> ordered,
        LinkRequest request,
        List<PlacedSegment> placed)
    {
        var cursor = 0L;
        var unassigned = new List<(NamedSourceObject Owner, int LinkOrder, int SegmentIndex, Segment Segment)>();

        for (var linkOrder = 0; linkOrder < ordered.Count; linkOrder++)
        {
            var owner = ordered[linkOrder];
            var segments = owner.SourceObject.Segments;

            var hasAbsolute = false;
            var hasRelocatable = false;
            foreach (var segment in segments)
            {
                hasAbsolute |= segment.Placement.Kind == SegmentPlacementKind.Absolute;
                hasRelocatable |= segment.Placement.EntryLabel is not null;
            }

            if (hasAbsolute && hasRelocatable)
            {
                return Result<IReadOnlyList<PlacedSegment>>.Failure(LinkErrors.Conflict(owner.SourceName));
            }

            for (var segmentIndex = 0; segmentIndex < segments.Count; segmentIndex++)
            {
                var segment = segments[segmentIndex];
                if (segment.Placement is { Kind: SegmentPlacementKind.Absolute, StartAddress: { } start })
                {
                    var put = Put(placed, owner, linkOrder, segmentIndex, segment, start.Value);
                    if (put.HasValue)
                    {
                        return Result<IReadOnlyList<PlacedSegment>>.Failure(put.Value);
                    }

                    var end = (long)start.Value + segment.Length;
                    if (end > cursor)
                    {
                        cursor = end;
                    }
                }
                else if (segment.Placement.Kind == SegmentPlacementKind.Unassigned)
                {
                    unassigned.Add((owner, linkOrder, segmentIndex, segment));
                }
            }
        }

        var groups = PlaceFloatingGroups(ordered, request, placed, cursor, out var afterGroups);
        if (groups.IsFailure)
        {
            return groups;
        }

        foreach (var (owner, linkOrder, segmentIndex, segment) in unassigned)
        {
            var put = Put(placed, owner, linkOrder, segmentIndex, segment, afterGroups);
            if (put.HasValue)
            {
                return Result<IReadOnlyList<PlacedSegment>>.Failure(put.Value);
            }

            afterGroups += segment.Length;
        }

        return Result<IReadOnlyList<PlacedSegment>>.Success(placed);
    }

    private static Result<IReadOnlyList<PlacedSegment>> PlaceFloatingGroups(
        IReadOnlyList<NamedSourceObject> ordered,
        LinkRequest request,
        List<PlacedSegment> placed,
        long cursor,
        out long afterGroups)
    {
        var groups = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var item in ordered)
        {
            foreach (var segment in item.SourceObject.Segments)
            {
                if (segment.Placement is { Kind: SegmentPlacementKind.Relocatable, GroupName: { } group })
                {
                    groups.Add(group);
                }
            }
        }

        var constraints = request.NamespacePlacements.ToDictionary(item => item.Name, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            // Apply the boundary once to the group, preserving the link order of its fragments.
            var groupCursor = cursor;
            if (constraints.TryGetValue(group, out var constraint))
            {
                groupCursor = AlignUp(constraint.Origin?.Value ?? cursor, constraint.Alignment);
            }

            for (var linkOrder = 0; linkOrder < ordered.Count; linkOrder++)
            {
                var owner = ordered[linkOrder];
                var segments = owner.SourceObject.Segments;
                for (var segmentIndex = 0; segmentIndex < segments.Count; segmentIndex++)
                {
                    var segment = segments[segmentIndex];
                    if (segment.Placement is { Kind: SegmentPlacementKind.Relocatable } placement
                        && string.Equals(placement.GroupName, group, StringComparison.Ordinal))
                    {
                        var aligned = AlignUp(groupCursor, placement.Alignment!.Value);
                        var put = Put(placed, owner, linkOrder, segmentIndex, segment, aligned);
                        if (put.HasValue)
                        {
                            afterGroups = cursor;
                            return Result<IReadOnlyList<PlacedSegment>>.Failure(put.Value);
                        }

                        groupCursor = aligned + segment.Length;
                        cursor = Math.Max(cursor, groupCursor);
                    }
                }
            }
        }

        afterGroups = cursor;
        return Result<IReadOnlyList<PlacedSegment>>.Success(placed);
    }

    private static Error? Put(
        List<PlacedSegment> placed,
        NamedSourceObject owner,
        int linkOrder,
        int segmentIndex,
        Segment segment,
        long start)
    {
        if (start < 0 || start + segment.Length > AddressSpaceSize)
        {
            return LinkErrors.AddressOverflow(
                $"segment '{segment.Id.Value}' of '{owner.SourceName}' at 0x{Hex(start)} with length {Dec(segment.Length)}");
        }

        placed.Add(new PlacedSegment(linkOrder, segmentIndex, owner, segment, start));
        return null;
    }

    private static long AlignUp(long cursor, int alignment) =>
        ((cursor + alignment - 1) / alignment) * alignment;

    private static Error? FindOverlap(IReadOnlyList<PlacedSegment> placed)
    {
        var ordered = placed
            .Where(segment => segment.Segment.Length > 0)
            .OrderBy(segment => segment.Start)
            .ThenByDescending(segment => segment.Segment.Length)
            .ThenBy(segment => segment.LinkOrder)
            .ThenBy(segment => segment.SegmentIndex)
            .ToArray();

        var end = 0L;
        PlacedSegment? establisher = null;
        foreach (var segment in ordered)
        {
            if (segment.Start < end && establisher is not null)
            {
                return LinkErrors.Overlap(
                    $"segment '{segment.Segment.Id.Value}' of '{segment.Owner.SourceName}' at 0x{Hex(segment.Start)} " +
                    $"overlaps segment '{establisher.Segment.Id.Value}' of '{establisher.Owner.SourceName}'");
            }

            var segmentEnd = segment.Start + segment.Segment.Length;
            if (segmentEnd > end)
            {
                end = segmentEnd;
                establisher = segment;
            }
        }

        return null;
    }

    private static Result<SortedDictionary<string, long>> CollectExports(
        IReadOnlyList<NamedSourceObject> ordered,
        IReadOnlyDictionary<Segment, long> startsBySegment)
    {
        var exports = new SortedDictionary<string, long>(StringComparer.Ordinal);

        for (var linkOrder = 0; linkOrder < ordered.Count; linkOrder++)
        {
            var owner = ordered[linkOrder];
            foreach (var segment in owner.SourceObject.Segments)
            {
                if (segment.Placement is { Kind: SegmentPlacementKind.Relocatable, EntryLabel: { } entry })
                {
                    if (!exports.TryAdd(entry, startsBySegment[segment]))
                    {
                        return Result<SortedDictionary<string, long>>.Failure(LinkErrors.DuplicatePublic(entry));
                    }
                }
            }

            foreach (var symbol in owner.SourceObject.PublicSymbols)
            {
                var value = symbol.Value switch
                {
                    SymbolValue.Absolute absolute => absolute.Value,
                    SymbolValue.InSegment inSegment => startsBySegment[FindSegment(owner, inSegment.Position.SegmentId)]
                        + inSegment.Position.Offset,
                    _ => throw new InvalidOperationException("Unknown public symbol value."),
                };

                if (!exports.TryAdd(symbol.Name, value))
                {
                    return Result<SortedDictionary<string, long>>.Failure(LinkErrors.DuplicatePublic(symbol.Name));
                }
            }
        }

        return Result<SortedDictionary<string, long>>.Success(exports);
    }

    private static Segment FindSegment(NamedSourceObject owner, SegmentId segmentId)
    {
        foreach (var segment in owner.SourceObject.Segments)
        {
            if (segment.Id == segmentId)
            {
                return segment;
            }
        }

        throw new InvalidOperationException("A public symbol references a segment its object does not own.");
    }

    private static Error? FindUnresolvedExtern(
        IReadOnlyList<NamedSourceObject> ordered,
        IReadOnlyDictionary<string, long> exports)
    {
        foreach (var owner in ordered)
        {
            foreach (var external in owner.SourceObject.ExternalReferences)
            {
                if (!exports.ContainsKey(external.Name))
                {
                    return LinkErrors.UnresolvedExtern(external.Name);
                }
            }
        }

        return null;
    }

    private Result<Dictionary<Segment, byte[]>> ApplyFixups(
        IReadOnlyList<NamedSourceObject> ordered,
        IReadOnlyDictionary<Segment, long> startsBySegment,
        IReadOnlyDictionary<string, long> exports)
    {
        var patched = new Dictionary<Segment, byte[]>();
        foreach (var owner in ordered)
        {
            foreach (var segment in owner.SourceObject.Segments)
            {
                patched[segment] = segment.CopyBytes();
            }

            foreach (var fixup in owner.SourceObject.Fixups)
            {
                var segment = FindSegment(owner, fixup.Position.SegmentId);
                var patchAddress = startsBySegment[segment] + fixup.Position.Offset;
                var symbols = WithRelocatableLocationSymbols(
                    fixup.ExpressionText,
                    owner,
                    startsBySegment,
                    exports,
                    segment);

                if (!_evaluator.TryEvaluate(fixup.ExpressionText, symbols, out var target))
                {
                    return Result<Dictionary<Segment, byte[]>>.Failure(
                        LinkErrors.UnresolvedFixup(owner.SourceName, fixup.ExpressionText));
                }

                var bytes = patched[segment];
                var width = fixup.Width == FixupWidth.Bits8 ? 8 : 16;
                if (fixup.Kind == FixupKind.Absolute)
                {
                    var maximum = width == 8 ? 0xFFL : 0xFFFFL;
                    if (target < 0 || target > maximum)
                    {
                        return Result<Dictionary<Segment, byte[]>>.Failure(LinkErrors.FixupRange(
                            $"source '{owner.SourceName}' segment '{segment.Id.Value}' offset {Dec(fixup.Position.Offset)}: " +
                            $"value {Dec(target)} does not fit a {Dec(width)}-bit absolute field"));
                    }

                    bytes[fixup.Position.Offset] = (byte)target;
                    if (width == 16)
                    {
                        bytes[fixup.Position.Offset + 1] = (byte)(target >> 8);
                    }
                }
                else
                {
                    var widthInBytes = width == 8 ? 1 : 2;
                    var delta = target - (patchAddress + widthInBytes);
                    var minimum = width == 8 ? -128L : -32768L;
                    var maximum = width == 8 ? 127L : 32767L;
                    if (delta < minimum || delta > maximum)
                    {
                        return Result<Dictionary<Segment, byte[]>>.Failure(LinkErrors.FixupRange(
                            $"source '{owner.SourceName}' segment '{segment.Id.Value}' offset {Dec(fixup.Position.Offset)}: " +
                            $"relative distance {Dec(delta)} does not fit a {Dec(width)}-bit field"));
                    }

                    bytes[fixup.Position.Offset] = (byte)(delta & 0xFF);
                    if (width == 16)
                    {
                        bytes[fixup.Position.Offset + 1] = (byte)((delta >> 8) & 0xFF);
                    }
                }
            }
        }

        return Result<Dictionary<Segment, byte[]>>.Success(patched);
    }

    private static IReadOnlyDictionary<string, long> WithRelocatableLocationSymbols(
        string expressionText,
        NamedSourceObject owner,
        IReadOnlyDictionary<Segment, long> startsBySegment,
        IReadOnlyDictionary<string, long> exports,
        Segment sourceSegment,
        Dictionary<string, ExpressionOrigin>? locations = null)
    {
        Dictionary<string, long>? symbols = null;
        var searchFrom = 0;
        while (searchFrom < expressionText.Length)
        {
            var markerStart = expressionText.IndexOf(RelocatableLocationMarkerPrefix, searchFrom, StringComparison.Ordinal);
            if (markerStart < 0)
            {
                break;
            }

            if (!IsFixupExpressionBoundaryBefore(expressionText, markerStart))
            {
                searchFrom = markerStart + RelocatableLocationMarkerPrefix.Length;
                continue;
            }

            var segmentIdStart = markerStart + RelocatableLocationMarkerPrefix.Length;
            var segmentIdEnd = segmentIdStart;
            while (segmentIdEnd < expressionText.Length && char.IsAsciiLetterOrDigit(expressionText[segmentIdEnd]))
            {
                segmentIdEnd++;
            }

            var hasSegmentId = segmentIdEnd > segmentIdStart
                && char.IsAsciiLetter(expressionText[segmentIdStart])
                && segmentIdEnd + 1 < expressionText.Length
                && expressionText[segmentIdEnd] == '_'
                && char.IsAsciiDigit(expressionText[segmentIdEnd + 1]);
            var offsetStart = hasSegmentId ? segmentIdEnd + 1 : segmentIdStart;
            var offsetEnd = offsetStart;
            while (offsetEnd < expressionText.Length && char.IsAsciiDigit(expressionText[offsetEnd]))
            {
                offsetEnd++;
            }

            if (offsetEnd == offsetStart
                || !int.TryParse(
                    expressionText.AsSpan(offsetStart, offsetEnd - offsetStart),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var offset))
            {
                searchFrom = offsetStart;
                continue;
            }

            var markerEnd = offsetEnd;
            while (markerEnd < expressionText.Length
                && (char.IsAsciiLetterOrDigit(expressionText[markerEnd])
                    || expressionText[markerEnd] is '_' or '.'))
            {
                markerEnd++;
            }

            if (!IsFixupExpressionBoundaryAfter(expressionText, markerEnd))
            {
                searchFrom = markerEnd;
                continue;
            }

            symbols ??= CopySymbols(exports);
            var marker = expressionText[markerStart..markerEnd];
            var targetSegment = hasSegmentId
                ? owner.SourceObject.Segments.FirstOrDefault(s => s.Id.Value == expressionText[segmentIdStart..segmentIdEnd])
                : sourceSegment;
            if (targetSegment is null)
            {
                searchFrom = markerEnd;
                continue;
            }
            locations?.TryAdd(marker, new ExpressionOrigin(targetSegment, offset));
            symbols[marker] = startsBySegment[targetSegment] + offset;
            searchFrom = markerEnd;
        }

        return symbols ?? exports;
    }

    private static bool IsFixupExpressionBoundaryBefore(string expressionText, int position) =>
        position == 0
        || char.IsWhiteSpace(expressionText[position - 1])
        || expressionText[position - 1] is '(' or ')' or '+' or '-' or '*' or '/' or '=' or '<' or '>' or '&' or '|' or '^' or '~';

    private static bool IsFixupExpressionBoundaryAfter(string expressionText, int position) =>
        position == expressionText.Length
        || char.IsWhiteSpace(expressionText[position])
        || expressionText[position] is '(' or ')' or '+' or '-' or '*' or '/' or '=' or '<' or '>' or '&' or '|' or '^' or '~';

    private static Dictionary<string, long> CopySymbols(IReadOnlyDictionary<string, long> source)
    {
        var copy = new Dictionary<string, long>(source.Count, StringComparer.Ordinal);
        foreach (var pair in source)
        {
            copy.Add(pair.Key, pair.Value);
        }

        return copy;
    }

    private static Result<Address?> ResolveEntry(LinkRequest request, IReadOnlyDictionary<string, long> exports)
    {
        if (request.Mode != LinkPlacementMode.IgnoreAllOrg)
        {
            return Result<Address?>.Success(null);
        }

        if (request.EntryAddress is { } entryAddress)
        {
            return Result<Address?>.Success(entryAddress);
        }

        var label = request.EntryLabel!;
        if (!exports.TryGetValue(label, out var value) || value < 0 || value > ushort.MaxValue)
        {
            return Result<Address?>.Failure(LinkErrors.NoEntry($"entry label '{label}' does not resolve to a 16-bit address"));
        }

        return Result<Address?>.Success(new Address((ushort)value));
    }

    private static IReadOnlyList<PlacedImage> SplitImages(
        IReadOnlyList<PlacedSegment> placed,
        IReadOnlyDictionary<Segment, byte[]> patched)
    {
        var ordered = placed
            .Where(segment => segment.Segment.Length > 0)
            .OrderBy(segment => segment.Start)
            .ToArray();

        var images = new List<PlacedImage>();
        var buffer = new List<byte>();
        var imageStart = 0L;
        var cursor = 0L;
        var open = false;

        foreach (var segment in ordered)
        {
            if (!open || segment.Start != cursor)
            {
                if (open)
                {
                    images.Add(new PlacedImage(new Address((ushort)imageStart), buffer.ToArray()));
                    buffer.Clear();
                }

                imageStart = segment.Start;
                cursor = segment.Start;
                open = true;
            }

            var bytes = patched[segment.Segment];
            buffer.AddRange(bytes);
            cursor += bytes.Length;
        }

        if (open)
        {
            images.Add(new PlacedImage(new Address((ushort)imageStart), buffer.ToArray()));
        }

        return images;
    }

    private static string Hex(long value) => value.ToString("X4", CultureInfo.InvariantCulture);

    private static string Dec(long value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class PlacedSegment
    {
        public PlacedSegment(int linkOrder, int segmentIndex, NamedSourceObject owner, Segment segment, long start)
        {
            LinkOrder = linkOrder;
            SegmentIndex = segmentIndex;
            Owner = owner;
            Segment = segment;
            Start = start;
        }

        public int LinkOrder { get; }

        public int SegmentIndex { get; }

        public NamedSourceObject Owner { get; }

        public Segment Segment { get; }

        public long Start { get; }
    }
}
