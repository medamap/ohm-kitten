using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// An immutable snapshot of one defined symbol: its name, binding kind,
/// current value, recorded reference count, and latest definition position.
/// Snapshots are sorted by name (ordinal) wherever the table exposes them,
/// so symbol output never depends on definition order (design §5.2).
/// </summary>
public readonly struct SymbolEntry : IEquatable<SymbolEntry>
{
    private readonly string? _name;

    internal SymbolEntry(
        string name,
        SymbolDefinitionKind kind,
        uint value,
        int referenceCount,
        SourceLocation? definitionLocation)
    {
        _name = name;
        Kind = kind;
        Value = value;
        ReferenceCount = referenceCount;
        DefinitionLocation = definitionLocation;
    }

    public string Name => _name ?? string.Empty;

    public SymbolDefinitionKind Kind { get; }

    public uint Value { get; }

    /// <summary>How many reference events were recorded for this name.</summary>
    public int ReferenceCount { get; }

    /// <summary>The latest definition position, when the caller supplied one.</summary>
    public SourceLocation? DefinitionLocation { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_name)
        && Kind != SymbolDefinitionKind.None
        && ReferenceCount >= 0
        && (!DefinitionLocation.HasValue || DefinitionLocation.Value.IsValid);

    public bool Equals(SymbolEntry other) =>
        string.Equals(_name, other._name, StringComparison.Ordinal)
        && Kind == other.Kind
        && Value == other.Value
        && ReferenceCount == other.ReferenceCount
        && Nullable.Equals(DefinitionLocation, other.DefinitionLocation);

    public override bool Equals(object? obj) => obj is SymbolEntry other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_name, Kind, Value, ReferenceCount, DefinitionLocation);

    public static bool operator ==(SymbolEntry left, SymbolEntry right) => left.Equals(right);

    public static bool operator !=(SymbolEntry left, SymbolEntry right) => !left.Equals(right);
}
