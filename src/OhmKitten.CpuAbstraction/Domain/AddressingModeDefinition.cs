namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One addressing mode of a pack: the operand-kind vocabulary entry that
/// instruction patterns reference by name (addendum §2.1). The mode declares
/// which structural value kind its operands carry and which concrete notation
/// shape they take; the generic statement parser matches both.
/// </summary>
public sealed class AddressingModeDefinition : IEquatable<AddressingModeDefinition>
{
    private readonly string? _name;

    public AddressingModeDefinition(string name, CpuOperandValueKind valueKind, OperandNotationKind notation)
    {
        ArgumentNullException.ThrowIfNull(name);

        _name = name;
        ValueKind = valueKind;
        Notation = notation;
    }

    public string Name => _name ?? string.Empty;

    public CpuOperandValueKind ValueKind { get; }

    /// <summary>The concrete spelling shape this mode accepts (matched by the statement parser).</summary>
    public OperandNotationKind Notation { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_name)
        && ValueKind is CpuOperandValueKind.Register
            or CpuOperandValueKind.Integer
            or CpuOperandValueKind.Address
            or CpuOperandValueKind.Condition
        && Notation is OperandNotationKind.Register
            or OperandNotationKind.Immediate
            or OperandNotationKind.IndirectRegister
            or OperandNotationKind.IndirectIndexed
            or OperandNotationKind.IndirectAbsolute
            or OperandNotationKind.Condition;

    public bool Equals(AddressingModeDefinition? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_name, other._name, StringComparison.Ordinal)
            && ValueKind == other.ValueKind
            && Notation == other.Notation;
    }

    public override bool Equals(object? obj) => obj is AddressingModeDefinition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_name, ValueKind, Notation);

    public static bool operator ==(AddressingModeDefinition? left, AddressingModeDefinition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(AddressingModeDefinition? left, AddressingModeDefinition? right) => !(left == right);
}
