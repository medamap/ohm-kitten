namespace OhmKitten.Common.Domain;

/// <summary>
/// One macro (or repeat-block) expansion occurrence. The expander hands a
/// fresh identifier to every expansion call, including every REPT iteration,
/// so macro-local labels stay distinct across repeated expansions: the
/// Symbols identity key is (definition id, expansion id, local name). Values
/// are one-based ordinals scoped to one expansion run, hence deterministic
/// (design §5.2). Later tickets (structured lowering, list output) read this
/// through <see cref="ExpansionFrame"/>.
/// </summary>
public readonly struct ExpansionId : IEquatable<ExpansionId>
{
    /// <summary>Creates one expansion identifier.</summary>
    /// <param name="value">The one-based ordinal; must be at least one.</param>
    public ExpansionId(int value)
    {
        if (value < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Expansion identifiers are one-based.");
        }

        Value = value;
    }

    /// <summary>The one-based ordinal of this expansion occurrence.</summary>
    public int Value { get; }

    public bool IsValid => Value >= 1;

    public bool Equals(ExpansionId other) => Value == other.Value;

    public override bool Equals(object? obj) => obj is ExpansionId other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode();

    public static bool operator ==(ExpansionId left, ExpansionId right) => left.Equals(right);

    public static bool operator !=(ExpansionId left, ExpansionId right) => !left.Equals(right);
}
