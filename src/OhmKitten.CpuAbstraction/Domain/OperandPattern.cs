namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One operand position of an instruction definition: the addressing mode it accepts plus optional fixed-register, fixed-condition, or width constraints.</summary>
public sealed class OperandPattern : IEquatable<OperandPattern>
{
    private readonly string? _modeName;
    private readonly string? _fixedRegister;
    private readonly string? _fixedCondition;

    public OperandPattern(string modeName, CpuOperandValueKind valueKind, int widthBits, string? fixedRegister)
        : this(modeName, valueKind, widthBits, fixedRegister, null, null)
    {
    }

    public OperandPattern(
        string modeName,
        CpuOperandValueKind valueKind,
        int widthBits,
        string? fixedRegister,
        string? fixedCondition)
        : this(modeName, valueKind, widthBits, fixedRegister, fixedCondition, null)
    {
    }

    public OperandPattern(
        string modeName,
        CpuOperandValueKind valueKind,
        int widthBits,
        string? fixedRegister,
        string? fixedCondition,
        uint? fixedValue)
    {
        ArgumentNullException.ThrowIfNull(modeName);

        _modeName = modeName;
        _fixedRegister = fixedRegister;
        _fixedCondition = fixedCondition;
        FixedValue = fixedValue;
        ValueKind = valueKind;
        WidthBits = widthBits;
    }

    public string ModeName => _modeName ?? string.Empty;

    public CpuOperandValueKind ValueKind { get; }

    public int WidthBits { get; }

    /// <summary>The only register this position accepts, or null for any register of the mode.</summary>
    public string? FixedRegister => _fixedRegister;

    /// <summary>The only condition code this position accepts, or null for any condition of the mode.</summary>
    public string? FixedCondition => _fixedCondition;

    /// <summary>The only literal numeric value this position accepts (e.g., IM 0/1/2, RST vectors), or null for any value.</summary>
    public uint? FixedValue { get; }

    public bool IsValid
    {
        get
        {
            var fixedConstraints = (_fixedRegister is not null ? 1 : 0)
                + (_fixedCondition is not null ? 1 : 0)
                + (FixedValue.HasValue ? 1 : 0);
            return !string.IsNullOrWhiteSpace(_modeName)
                && WidthBits > 0
                && (_fixedRegister is null || !string.IsNullOrWhiteSpace(_fixedRegister))
                && (_fixedCondition is null || !string.IsNullOrWhiteSpace(_fixedCondition))
                && fixedConstraints <= 1;
        }
    }

    public bool Equals(OperandPattern? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_modeName, other._modeName, StringComparison.Ordinal)
            && ValueKind == other.ValueKind
            && WidthBits == other.WidthBits
            && string.Equals(_fixedRegister, other._fixedRegister, StringComparison.Ordinal)
            && string.Equals(_fixedCondition, other._fixedCondition, StringComparison.Ordinal)
            && FixedValue == other.FixedValue;
    }

    public override bool Equals(object? obj) => obj is OperandPattern other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_modeName, ValueKind, WidthBits, _fixedRegister, _fixedCondition, FixedValue);

    public static bool operator ==(OperandPattern? left, OperandPattern? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(OperandPattern? left, OperandPattern? right) => !(left == right);
}
