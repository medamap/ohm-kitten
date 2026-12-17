namespace OhmKitten.Symbols.Domain;

/// <summary>
/// The resolution outcome of one reference event: the current value when the
/// name is defined, or an unresolved marker for a not-currently-known name
/// (a forward reference). An unresolved result never substitutes a
/// placeholder value; reading <see cref="Value"/> unless
/// <see cref="IsResolved"/> is true throws.
/// </summary>
public readonly struct SymbolReferenceResult : IEquatable<SymbolReferenceResult>
{
    private readonly uint _value;

    private SymbolReferenceResult(bool isResolved, uint value)
    {
        IsResolved = isResolved;
        _value = value;
    }

    public bool IsResolved { get; }

    /// <summary>Gets the current value; only valid for resolved results.</summary>
    public uint Value => IsResolved
        ? _value
        : throw new InvalidOperationException("An unresolved symbol reference has no value.");

    public static SymbolReferenceResult Resolved(uint value) =>
        new(true, value);

    public static SymbolReferenceResult Unresolved() =>
        new(false, 0);

    public bool Equals(SymbolReferenceResult other) =>
        IsResolved == other.IsResolved && _value == other._value;

    public override bool Equals(object? obj) => obj is SymbolReferenceResult other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(IsResolved, _value);

    public static bool operator ==(SymbolReferenceResult left, SymbolReferenceResult right) => left.Equals(right);

    public static bool operator !=(SymbolReferenceResult left, SymbolReferenceResult right) => !left.Equals(right);
}
