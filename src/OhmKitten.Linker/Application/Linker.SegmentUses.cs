using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;

namespace OhmKitten.Linker.Application;

public sealed partial class Linker
{
    /// <summary>Preview locally decidable checks without placing or patching the object.</summary>
    public Error? PreviewSegmentUses(NamedSourceObject owner)
    {
        var obj = owner.SourceObject;
        if (obj.Mode == AssemblyMode.Traditional && obj.PublicExpressions.Count == 0) return null;
        var starts = obj.Segments.ToDictionary(s => s, s => (long)(s.Placement.StartAddress?.Value ?? 0));
        var exports = CollectExports([owner], starts);
        return exports.IsSuccess
            ? CheckSegmentUses([owner], new LinkRequest(LinkPlacementMode.RespectAllOrg), starts, exports.Value)
            : null;
    }

    private Error? CheckSegmentUses(IReadOnlyList<NamedSourceObject> objects, LinkRequest request,
        IReadOnlyDictionary<Segment, long> starts, IReadOnlyDictionary<string, long> exports)
    {
        bool Modern(NamedSourceObject owner) =>
            !request.ForceTraditional && owner.SourceObject.Mode == AssemblyMode.Modern;

        if (!objects.Any(Modern) && objects.All(o => o.SourceObject.PublicExpressions.Count == 0)) return null;

        // Even a Traditional provider can supply a position to a Modern consumer.
        var origins = new Dictionary<string, ExpressionOrigin>(StringComparer.Ordinal);
        var formulas = new Dictionary<string, (NamedSourceObject Owner, string Text)>(StringComparer.Ordinal);
        foreach (var owner in objects)
        {
            foreach (var segment in owner.SourceObject.Segments)
                if (segment.Placement.EntryLabel is { } entry) origins[entry] = new(segment, 0);

            foreach (var symbol in owner.SourceObject.PublicSymbols)
                if (symbol.Value is SymbolValue.InSegment { Position: var position })
                    origins[symbol.Name] = new(FindSegment(owner, position.SegmentId), position.Offset);

            foreach (var (name, text) in owner.SourceObject.PublicExpressions)
                formulas[name] = (owner, text);
        }

        ExpressionOrigin Resolve(string name)
        {
            if (origins.TryGetValue(name, out var known)) return known;
            if (!formulas.Remove(name, out var formula)) return default;
            return origins[name] = Analyze(formula.Owner, formula.Text, formula.Owner.SourceObject.Segments.FirstOrDefault());
        }

        ExpressionOrigin Analyze(NamedSourceObject owner, string text, Segment? segment)
        {
            var locations = new Dictionary<string, ExpressionOrigin>(StringComparer.Ordinal);
            var values = segment is null ? exports :
                WithRelocatableLocationSymbols(text, owner, starts, exports, segment, locations);
            return _evaluator.GetOrigin(text, values,
                name => locations.TryGetValue(name, out var location) ? location : Resolve(name));
        }

        foreach (var owner in objects)
        {
            var obj = owner.SourceObject;
            var exported = obj.PublicSymbols.Select(symbol => symbol.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var name in obj.PublicExpressions.Keys)
            {
                if (exported.Contains(name)) continue;
                var origin = Resolve(name);
                if (Modern(owner) && Check(owner, name, origin) is { } error) return error;
                // Legacy links cannot represent these exports. Preserve their existing diagnostic.
                return new Error("OHM-SYN-001", origin.Segment is null
                    ? "A namespace EQU must resolve to one relocatable label plus an absolute value."
                    : $"Cannot export '{name}': its position is outside the relocatable segment.");
            }

            if (!Modern(owner)) continue;
            foreach (var symbol in obj.PublicSymbols)
                if (Check(owner, symbol.Name, Resolve(symbol.Name)) is { } error) return error;

            foreach (var expression in obj.NumericExpressions)
            {
                var origin = Analyze(owner, expression, obj.Segments.FirstOrDefault());
                if (origin.CrossSegment) return Check(owner, expression, origin);
            }

            foreach (var fixup in obj.Fixups)
            {
                var origin = Analyze(owner, fixup.ExpressionText, FindSegment(owner, fixup.Position.SegmentId));
                if (Check(owner, fixup.ExpressionText, origin) is { } error) return error;
            }
        }

        return null;
    }

    private static Error? Check(NamedSourceObject owner, string use, ExpressionOrigin origin)
    {
        if (origin.CrossSegment)
            return new Error("LINK_SEGMENT_DISTANCE",
                $"Source '{owner.SourceName}' uses a distance across segments in '{use}'.");
        if (origin.Segment is { } segment && (origin.Offset < 0 || origin.Offset >= segment.Length))
            return new Error("LINK_SEGMENT_POSITION",
                $"Source '{owner.SourceName}' uses '{use}' at offset {origin.Offset} outside segment '{segment.Id.Value}' (length {segment.Length}).");
        return null;
    }
}
