using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// A single-pass symbol table: definition and reference events in,
/// resolved values and diagnostics out (design §2.1 R2). Each session pass
/// fills its own table; pass-to-pass comparison is the separate, pure
/// <see cref="SymbolPhaseChecker"/> so this table carries no pass mode.
/// Name matching is an exact ordinal comparison over opaque name text
/// (provisional; case rules are not in the design documents, and scope
/// spellings such as :: and $$ stay unresolved until the scope ticket).
/// Snapshots and diagnostics come out sorted by name (design §5.2).
/// This table is mutable session state for one pass and is not thread-safe.
/// </summary>
public sealed class SymbolTable
{
    private const string DuplicateDefinitionCode = "OHM-SYM-001";
    private const string DuplicateDefinitionMessage = "Dup def label";
    private const string UndefinedLabelCode = "OHM-SYM-002";
    private const string UndefinedLabelMessage = "Undef label";

    private readonly Dictionary<string, MutableEntry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PendingReference> _pending = new(StringComparer.Ordinal);

    /// <summary>Gets how many names are currently defined.</summary>
    public int Count => _entries.Count;

    /// <summary>
    /// Defines one name. The first definition wins its kind; a redefinition
    /// is accepted when both bindings are ASET (latest value wins) or when
    /// the kind matches and the value is unchanged (the same-value
    /// exception). Any other redefinition — a changed value or a changed
    /// kind (both provisional) — keeps the old binding and reports
    /// OHM-SYM-001. References recorded before the definition transfer
    /// their count to the new entry.
    /// </summary>
    /// <param name="name">The exact name text; never null or blank.</param>
    /// <param name="kind">How the binding is introduced; never None.</param>
    /// <param name="value">The defined value, kept as supplied.</param>
    /// <param name="location">The definition position, when known.</param>
    /// <returns>The diagnostics for this event; empty when clean.</returns>
    public IReadOnlyList<Diagnostic> Define(
        string name,
        SymbolDefinitionKind kind,
        uint value,
        SourceLocation? location)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A symbol name must not be blank.", nameof(name));
        }

        if (kind != SymbolDefinitionKind.Label
            && kind != SymbolDefinitionKind.Equ
            && kind != SymbolDefinitionKind.Aset)
        {
            throw new ArgumentException("A symbol definition requires a label, EQU, or ASET kind.", nameof(kind));
        }

        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A definition location must be valid when supplied.", nameof(location));
        }

        if (!_entries.TryGetValue(name, out var entry))
        {
            var referenceCount = 0;
            if (_pending.TryGetValue(name, out var pending))
            {
                referenceCount = pending.Count;
                _pending.Remove(name);
            }

            _entries.Add(name, new MutableEntry(kind, value, referenceCount, location));
            return Array.Empty<Diagnostic>();
        }

        if (entry.Kind == kind && (kind == SymbolDefinitionKind.Aset || entry.Value == value))
        {
            entry.Value = value;
            if (location.HasValue)
            {
                entry.DefinitionLocation = location;
            }

            return Array.Empty<Diagnostic>();
        }

        var detail = entry.Kind == kind
            ? string.Concat("'", name, "' is already defined.")
            : string.Concat("'", name, "' is already defined as ", KindWord(entry.Kind), ".");

        return new[]
        {
            new Diagnostic(Code(DuplicateDefinitionCode), location, string.Concat(DuplicateDefinitionMessage, ": ", detail))
        };
    }

    /// <summary>
    /// Records one reference event and resolves the name against the current
    /// definitions. A not-currently-known name (a forward reference) is kept
    /// as pending with its first position; defining it later transfers the
    /// count, and names still pending at the end surface through
    /// <see cref="CollectUndefinedReferenceDiagnostics"/>.
    /// </summary>
    /// <param name="name">The exact name text; never null or blank.</param>
    /// <param name="location">The reference position, when known.</param>
    /// <returns>The current value, or an unresolved marker.</returns>
    public SymbolReferenceResult Reference(string name, SourceLocation? location)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A symbol name must not be blank.", nameof(name));
        }

        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A reference location must be valid when supplied.", nameof(location));
        }

        if (_entries.TryGetValue(name, out var entry))
        {
            entry.ReferenceCount++;
            return SymbolReferenceResult.Resolved(entry.Value);
        }

        if (_pending.TryGetValue(name, out var pending))
        {
            pending.Count++;
        }
        else
        {
            _pending.Add(name, new PendingReference(1, location));
        }

        return SymbolReferenceResult.Unresolved();
    }

    /// <summary>Looks one name up without recording a reference.</summary>
    /// <param name="name">The exact name text; never null.</param>
    /// <param name="value">The current value when the name is defined.</param>
    /// <returns>True when the name is defined.</returns>
    public bool TryResolve(string name, out uint value)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
        {
            value = 0;
            return false;
        }

        if (_entries.TryGetValue(name, out var entry))
        {
            value = entry.Value;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Reports OHM-SYM-002 for every referenced-but-never-defined name,
    /// sorted by name. The session calls this once the defining pass is
    /// complete; calling it mid-pass would flag forward references.
    /// </summary>
    /// <returns>One diagnostic per undefined name; empty when clean.</returns>
    public IReadOnlyList<Diagnostic> CollectUndefinedReferenceDiagnostics()
    {
        if (_pending.Count == 0)
        {
            return Array.Empty<Diagnostic>();
        }

        var names = new List<string>(_pending.Keys);
        names.Sort(StringComparer.Ordinal);

        var diagnostics = new List<Diagnostic>(names.Count);
        foreach (var name in names)
        {
            var pending = _pending[name];
            diagnostics.Add(new Diagnostic(
                Code(UndefinedLabelCode),
                pending.FirstLocation,
                string.Concat(UndefinedLabelMessage, ": '", name, "' is referenced but never defined.")));
        }

        return diagnostics;
    }

    /// <summary>Gets one snapshot per defined name, sorted by name.</summary>
    /// <returns>The defined entries in name order.</returns>
    public IReadOnlyList<SymbolEntry> GetEntries()
    {
        if (_entries.Count == 0)
        {
            return Array.Empty<SymbolEntry>();
        }

        var names = new List<string>(_entries.Keys);
        names.Sort(StringComparer.Ordinal);

        var entries = new List<SymbolEntry>(names.Count);
        foreach (var name in names)
        {
            var entry = _entries[name];
            entries.Add(new SymbolEntry(name, entry.Kind, entry.Value, entry.ReferenceCount, entry.DefinitionLocation));
        }

        return entries;
    }

    private static string KindWord(SymbolDefinitionKind kind) =>
        kind switch
        {
            SymbolDefinitionKind.Label => "a label",
            SymbolDefinitionKind.Equ => "an EQU constant",
            SymbolDefinitionKind.Aset => "an ASET variable",
            _ => "another kind"
        };

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }

    private sealed class MutableEntry
    {
        public MutableEntry(SymbolDefinitionKind kind, uint value, int referenceCount, SourceLocation? definitionLocation)
        {
            Kind = kind;
            Value = value;
            ReferenceCount = referenceCount;
            DefinitionLocation = definitionLocation;
        }

        public SymbolDefinitionKind Kind { get; }

        public uint Value { get; set; }

        public int ReferenceCount { get; set; }

        public SourceLocation? DefinitionLocation { get; set; }
    }

    private sealed class PendingReference
    {
        public PendingReference(int count, SourceLocation? firstLocation)
        {
            Count = count;
            FirstLocation = firstLocation;
        }

        public int Count { get; set; }

        public SourceLocation? FirstLocation { get; }
    }
}
