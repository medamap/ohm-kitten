namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Condition on a numeric literal's spelling (E6): radix, digit count bounds, and affix presence. Each set member must hold; null members are not consulted.</summary>
public sealed class LiteralNotationCondition : IEquatable<LiteralNotationCondition>
{
    public LiteralNotationCondition(int? radix, int? minDigits, int? maxDigits, bool? hasPrefix, bool? hasSuffix)
    {
        Radix = radix;
        MinDigits = minDigits;
        MaxDigits = maxDigits;
        HasPrefix = hasPrefix;
        HasSuffix = hasSuffix;
    }

    public int? Radix { get; }

    public int? MinDigits { get; }

    public int? MaxDigits { get; }

    public bool? HasPrefix { get; }

    public bool? HasSuffix { get; }

    public bool IsValid =>
        (!Radix.HasValue || Radix.Value is 2 or 8 or 10 or 16)
        && (!MinDigits.HasValue || MinDigits.Value >= 0)
        && (!MaxDigits.HasValue || MaxDigits.Value >= 0)
        && (!MinDigits.HasValue || !MaxDigits.HasValue || MinDigits.Value <= MaxDigits.Value);

    public bool Equals(LiteralNotationCondition? other)
    {
        if (other is null)
        {
            return false;
        }

        return Radix == other.Radix
            && MinDigits == other.MinDigits
            && MaxDigits == other.MaxDigits
            && HasPrefix == other.HasPrefix
            && HasSuffix == other.HasSuffix;
    }

    public override bool Equals(object? obj) => obj is LiteralNotationCondition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Radix, MinDigits, MaxDigits, HasPrefix, HasSuffix);

    public static bool operator ==(LiteralNotationCondition? left, LiteralNotationCondition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(LiteralNotationCondition? left, LiteralNotationCondition? right) => !(left == right);
}
