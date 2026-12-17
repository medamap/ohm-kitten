namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Where one named encoding field takes its value from: fixed bits, one operand position, or one assembler state variable (E4).</summary>
public sealed class FieldValueSource : IEquatable<FieldValueSource>
{
    private readonly string? _stateVariable;

    private FieldValueSource(FieldValueSourceKind kind, uint fixedBits, int operandIndex, string? stateVariable)
    {
        Kind = kind;
        FixedBits = fixedBits;
        OperandIndex = operandIndex;
        _stateVariable = stateVariable;
    }

    public FieldValueSourceKind Kind { get; }

    public uint FixedBits { get; }

    public int OperandIndex { get; }

    public string? StateVariable => _stateVariable;

    public bool IsValid =>
        Kind switch
        {
            FieldValueSourceKind.Fixed => _stateVariable is null && OperandIndex == 0,
            FieldValueSourceKind.Operand => _stateVariable is null && OperandIndex >= 0,
            FieldValueSourceKind.State => !string.IsNullOrWhiteSpace(_stateVariable) && OperandIndex == 0,
            _ => false,
        };

    public static FieldValueSource Fixed(uint bits) => new(FieldValueSourceKind.Fixed, bits, 0, null);

    public static FieldValueSource FromOperand(int operandIndex) => new(FieldValueSourceKind.Operand, 0, operandIndex, null);

    public static FieldValueSource FromState(string variableName)
    {
        ArgumentNullException.ThrowIfNull(variableName);
        return new(FieldValueSourceKind.State, 0, 0, variableName);
    }

    public bool Equals(FieldValueSource? other)
    {
        if (other is null)
        {
            return false;
        }

        return Kind == other.Kind
            && FixedBits == other.FixedBits
            && OperandIndex == other.OperandIndex
            && string.Equals(_stateVariable, other._stateVariable, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => obj is FieldValueSource other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, FixedBits, OperandIndex, _stateVariable);

    public static bool operator ==(FieldValueSource? left, FieldValueSource? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(FieldValueSource? left, FieldValueSource? right) => !(left == right);
}
