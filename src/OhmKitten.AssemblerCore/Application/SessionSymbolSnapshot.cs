using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>Read-only snapshot of one symbol captured at the end of a session.</summary>
public sealed class SessionSymbolSnapshot : IEquatable<SessionSymbolSnapshot>
{
    public SessionSymbolSnapshot(
        string name,
        string kind,
        uint value,
        int referenceCount,
        SourceLocation? definitionLocation = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A symbol name must not be empty.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(kind))
        {
            throw new ArgumentException("A symbol kind must not be empty.", nameof(kind));
        }

        if (referenceCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(referenceCount), "Reference count must not be negative.");
        }

        if (definitionLocation.HasValue && !definitionLocation.Value.IsValid)
        {
            throw new ArgumentException("A definition location must be valid when supplied.", nameof(definitionLocation));
        }

        Name = name;
        Kind = kind;
        Value = value;
        ReferenceCount = referenceCount;
        DefinitionLocation = definitionLocation;
    }

    public string Name { get; }

    public string Kind { get; }

    public uint Value { get; }

    public int ReferenceCount { get; }

    public SourceLocation? DefinitionLocation { get; }

    public bool Equals(SessionSymbolSnapshot? other) =>
        other is not null
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && string.Equals(Kind, other.Kind, StringComparison.Ordinal)
        && Value == other.Value
        && ReferenceCount == other.ReferenceCount
        && Nullable.Equals(DefinitionLocation, other.DefinitionLocation);

    public override bool Equals(object? obj) => obj is SessionSymbolSnapshot other && Equals(other);

    public override int GetHashCode() =>
        HashCode.Combine(
            StringComparer.Ordinal.GetHashCode(Name),
            StringComparer.Ordinal.GetHashCode(Kind),
            Value,
            ReferenceCount,
            DefinitionLocation);
}
