namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One argument of one synthesis step (E5): either an outer-operand binding or a fixed register/value.</summary>
public sealed class SynthesisArgument : IEquatable<SynthesisArgument>
{
    private readonly string? _fixedRegister;

    private SynthesisArgument(SynthesisArgumentKind kind, int outerOperandIndex, string? fixedRegister, int fixedValue)
    {
        Kind = kind;
        OuterOperandIndex = outerOperandIndex;
        _fixedRegister = fixedRegister;
        FixedValue = fixedValue;
    }

    public SynthesisArgumentKind Kind { get; }

    public int OuterOperandIndex { get; }

    public string? FixedRegister => _fixedRegister;

    public int FixedValue { get; }

    public bool IsValid =>
        Kind switch
        {
            SynthesisArgumentKind.OuterOperand => OuterOperandIndex >= 0 && _fixedRegister is null,
            SynthesisArgumentKind.FixedRegister => !string.IsNullOrWhiteSpace(_fixedRegister) && OuterOperandIndex == 0,
            SynthesisArgumentKind.FixedValue => _fixedRegister is null && OuterOperandIndex == 0,
            _ => false,
        };

    public static SynthesisArgument BoundOperand(int outerOperandIndex) =>
        new(SynthesisArgumentKind.OuterOperand, outerOperandIndex, null, 0);

    public static SynthesisArgument Register(string registerName)
    {
        ArgumentNullException.ThrowIfNull(registerName);
        return new(SynthesisArgumentKind.FixedRegister, 0, registerName, 0);
    }

    public static SynthesisArgument Value(int fixedValue) =>
        new(SynthesisArgumentKind.FixedValue, 0, null, fixedValue);

    public bool Equals(SynthesisArgument? other)
    {
        if (other is null)
        {
            return false;
        }

        return Kind == other.Kind
            && OuterOperandIndex == other.OuterOperandIndex
            && string.Equals(_fixedRegister, other._fixedRegister, StringComparison.Ordinal)
            && FixedValue == other.FixedValue;
    }

    public override bool Equals(object? obj) => obj is SynthesisArgument other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, OuterOperandIndex, _fixedRegister, FixedValue);

    public static bool operator ==(SynthesisArgument? left, SynthesisArgument? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(SynthesisArgument? left, SynthesisArgument? right) => !(left == right);
}
