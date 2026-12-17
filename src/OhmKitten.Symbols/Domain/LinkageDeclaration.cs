using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// An immutable snapshot of one PUBLIC or EXTRN declaration: the name exactly
/// as declared and its first declaration position. Snapshots are sorted by
/// name (ordinal) wherever the linkage exposes them, so declaration output
/// never depends on declaration order (design §5.2).
/// </summary>
public readonly struct LinkageDeclaration : IEquatable<LinkageDeclaration>
{
    private readonly string? _name;

    internal LinkageDeclaration(string name, SourceLocation? location)
    {
        _name = name;
        Location = location;
    }

    public string Name => _name ?? string.Empty;

    /// <summary>The first declaration position, when the caller supplied one.</summary>
    public SourceLocation? Location { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_name)
        && (!Location.HasValue || Location.Value.IsValid);

    public bool Equals(LinkageDeclaration other) =>
        string.Equals(_name, other._name, StringComparison.Ordinal)
        && Nullable.Equals(Location, other.Location);

    public override bool Equals(object? obj) => obj is LinkageDeclaration other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_name, Location);

    public static bool operator ==(LinkageDeclaration left, LinkageDeclaration right) => left.Equals(right);

    public static bool operator !=(LinkageDeclaration left, LinkageDeclaration right) => !left.Equals(right);
}
