namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One operand with symbols and expressions already resolved by the session: the encoder input. Only the active kind's payload is set; literals keep their notation for E6 rules.</summary>
public sealed class CpuResolvedOperand : IEquatable<CpuResolvedOperand>
{
    private CpuResolvedOperand(CpuResolvedOperandKind kind, uint value, CpuOperandLiteral? literal)
    {
        Kind = kind;
        Value = value;
        Literal = literal;
    }

    public CpuResolvedOperandKind Kind { get; }

    public uint Value { get; }

    public CpuOperandLiteral? Literal { get; }

    public bool IsValid =>
        Kind switch
        {
            CpuResolvedOperandKind.RegisterCode => Literal is null,
            CpuResolvedOperandKind.Integer => true,
            CpuResolvedOperandKind.Address => Literal is null,
            CpuResolvedOperandKind.ConditionCode => Literal is null,
            _ => false,
        };

    public static CpuResolvedOperand RegisterCode(uint code) => new(CpuResolvedOperandKind.RegisterCode, code, null);

    public static CpuResolvedOperand Integer(uint value, CpuOperandLiteral? literal) =>
        new(CpuResolvedOperandKind.Integer, value, literal);

    public static CpuResolvedOperand Address(uint value) => new(CpuResolvedOperandKind.Address, value, null);

    public static CpuResolvedOperand ConditionCode(uint code) => new(CpuResolvedOperandKind.ConditionCode, code, null);

    public bool Equals(CpuResolvedOperand? other)
    {
        if (other is null || Kind != other.Kind || Value != other.Value)
        {
            return false;
        }

        return Literal is null ? other.Literal is null : Literal.Equals(other.Literal);
    }

    public override bool Equals(object? obj) => obj is CpuResolvedOperand other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, Value, Literal);

    public static bool operator ==(CpuResolvedOperand? left, CpuResolvedOperand? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuResolvedOperand? left, CpuResolvedOperand? right) => !(left == right);
}
