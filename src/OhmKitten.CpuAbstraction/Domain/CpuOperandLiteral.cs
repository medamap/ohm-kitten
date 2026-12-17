namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One numeric literal's value paired with its spelling (design v1.0 §5.4: value and original notation travel together). Owned by CpuAbstraction so pack interpretation never depends on Syntax.</summary>
public sealed class CpuOperandLiteral : IEquatable<CpuOperandLiteral>
{
    private readonly string? _originalText;

    public CpuOperandLiteral(uint value, string originalText, int radix, int digits, bool hasPrefix, bool hasSuffix)
        : this(value, originalText, radix, digits, hasPrefix, hasSuffix, CpuLiteralProvenance.SourceLiteral)
    {
    }

    public CpuOperandLiteral(
        uint value,
        string originalText,
        int radix,
        int digits,
        bool hasPrefix,
        bool hasSuffix,
        CpuLiteralProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(originalText);

        Value = value;
        _originalText = originalText;
        Radix = radix;
        Digits = digits;
        HasPrefix = hasPrefix;
        HasSuffix = hasSuffix;
        Provenance = provenance;
    }

    public uint Value { get; }

    public string OriginalText => _originalText ?? string.Empty;

    public int Radix { get; }

    public int Digits { get; }

    public bool HasPrefix { get; }

    public bool HasSuffix { get; }

    public CpuLiteralProvenance Provenance { get; }

    public bool IsSourceLiteral => Provenance == CpuLiteralProvenance.SourceLiteral;

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_originalText)
        && Radix is 2 or 8 or 10 or 16
        && Digits >= 0
        && Provenance is CpuLiteralProvenance.Derived or CpuLiteralProvenance.SourceLiteral;

    /// <summary>Whether this spelling satisfies one E6 notation condition. Derived values always fail closed.</summary>
    public bool Satisfies(LiteralNotationCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        if (!IsSourceLiteral)
        {
            return false;
        }

        if (condition.Radix.HasValue && condition.Radix.Value != Radix)
        {
            return false;
        }

        if (condition.MinDigits.HasValue && Digits < condition.MinDigits.Value)
        {
            return false;
        }

        if (condition.MaxDigits.HasValue && Digits > condition.MaxDigits.Value)
        {
            return false;
        }

        if (condition.HasPrefix.HasValue && condition.HasPrefix.Value != HasPrefix)
        {
            return false;
        }

        if (condition.HasSuffix.HasValue && condition.HasSuffix.Value != HasSuffix)
        {
            return false;
        }

        return true;
    }

    public bool Equals(CpuOperandLiteral? other)
    {
        if (other is null)
        {
            return false;
        }

        return Value == other.Value
            && string.Equals(_originalText, other._originalText, StringComparison.Ordinal)
            && Radix == other.Radix
            && Digits == other.Digits
            && HasPrefix == other.HasPrefix
            && HasSuffix == other.HasSuffix
            && Provenance == other.Provenance;
    }

    public override bool Equals(object? obj) => obj is CpuOperandLiteral other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Value, _originalText, Radix, Digits, HasPrefix, HasSuffix, Provenance);

    public static bool operator ==(CpuOperandLiteral? left, CpuOperandLiteral? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuOperandLiteral? left, CpuOperandLiteral? right) => !(left == right);
}
