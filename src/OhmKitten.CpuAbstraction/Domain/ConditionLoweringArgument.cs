namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One argument of a lowering step: a binding kind plus the fixed register name or fixed immediate value when required.</summary>
public sealed class ConditionLoweringArgument : IEquatable<ConditionLoweringArgument>
{
    private readonly string? _fixedRegister;

    public ConditionLoweringArgument(ConditionLoweringArgumentKind kind, string? fixedRegister)
        : this(kind, fixedRegister, null)
    {
    }

    public ConditionLoweringArgument(ConditionLoweringArgumentKind kind, string? fixedRegister, uint? fixedImmediate)
    {
        Kind = kind;
        _fixedRegister = fixedRegister;
        FixedImmediate = fixedImmediate;
    }

    public ConditionLoweringArgumentKind Kind { get; }

    /// <summary>The fixed register; set only for the fixed-register kind.</summary>
    public string? FixedRegister => _fixedRegister;

    /// <summary>The fixed immediate integer; set only for the fixed-immediate kind.</summary>
    public uint? FixedImmediate { get; }

    public bool IsValid =>
        Kind switch
        {
            ConditionLoweringArgumentKind.LeftRegister => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.RightImmediate => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.ImmediateHighByte => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.ImmediateLowByte => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.FixedRegister => !string.IsNullOrWhiteSpace(_fixedRegister) && FixedImmediate is null,
            ConditionLoweringArgumentKind.RightRegister => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.BitNumber => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.LeftMemoryOperand => _fixedRegister is null && FixedImmediate is null,
            ConditionLoweringArgumentKind.FixedImmediate => _fixedRegister is null && FixedImmediate.HasValue,
            _ => false,
        };

    public bool Equals(ConditionLoweringArgument? other)
    {
        if (other is null)
        {
            return false;
        }

        return Kind == other.Kind
            && string.Equals(_fixedRegister, other._fixedRegister, StringComparison.Ordinal)
            && FixedImmediate == other.FixedImmediate;
    }

    public override bool Equals(object? obj) => obj is ConditionLoweringArgument other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, _fixedRegister, FixedImmediate);

    public static bool operator ==(ConditionLoweringArgument? left, ConditionLoweringArgument? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ConditionLoweringArgument? left, ConditionLoweringArgument? right) => !(left == right);
}
