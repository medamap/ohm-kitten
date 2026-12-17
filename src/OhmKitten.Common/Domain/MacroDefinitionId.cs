namespace OhmKitten.Common.Domain;

/// <summary>
/// One macro definition identity. The macro table hands a fresh identifier
/// to every definition (a redefinition takes a new one) and to every
/// repeat-block occurrence, so the Symbols local-label key (definition id,
/// expansion id, local name) also distinguishes repeat iterations from
/// macro bodies. Values are one-based ordinals scoped to one expansion run,
/// hence deterministic (design §5.2).
/// </summary>
public readonly struct MacroDefinitionId : IEquatable<MacroDefinitionId>
{
    /// <summary>Creates one macro-definition identifier.</summary>
    /// <param name="value">The one-based ordinal; must be at least one.</param>
    public MacroDefinitionId(int value)
    {
        if (value < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Macro-definition identifiers are one-based.");
        }

        Value = value;
    }

    /// <summary>The one-based ordinal of this definition.</summary>
    public int Value { get; }

    public bool IsValid => Value >= 1;

    public bool Equals(MacroDefinitionId other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is MacroDefinitionId other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(MacroDefinitionId left, MacroDefinitionId right) => left.Equals(right);

    public static bool operator !=(MacroDefinitionId left, MacroDefinitionId right) => !left.Equals(right);
}
