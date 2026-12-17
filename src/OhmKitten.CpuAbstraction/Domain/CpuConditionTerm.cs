namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One leaf of the generic condition tree: a number, a name, the current address, a memory reference, a bit test, or a pre-decremented/incremented operand. Only the active kind's payload is set. Number leaves may carry the source literal spelling so lowering preserves the notation (design v1.0 §5.4) into emitted immediates.</summary>
public sealed class CpuConditionTerm : IEquatable<CpuConditionTerm>
{
    private readonly string? _name;
    private readonly string? _memoryForm;
    private readonly CpuOperand? _memoryOperand;

    private CpuConditionTerm(
        CpuConditionTermKind kind,
        uint number,
        string? name,
        CpuOperandLiteral? literal,
        string? memoryForm = null,
        CpuOperand? memoryOperand = null)
    {
        Kind = kind;
        Number = number;
        _name = name;
        Literal = literal;
        _memoryForm = memoryForm;
        _memoryOperand = memoryOperand;
    }

    public CpuConditionTermKind Kind { get; }

    public uint Number { get; }

    public string? Name => _name;

    /// <summary>The source spelling of a number leaf, or null when the session translated a bare value.</summary>
    public CpuOperandLiteral? Literal { get; }

    /// <summary>The memory addressing form tag (e.g. "(HL)", "(DE)", "(nn)", "(IX+d)") when the term targets memory; null for registers.</summary>
    public string? MemoryForm => _memoryForm;

    /// <summary>The raw memory operand (e.g. Expression("(DE)") or Expression("(1000H)")) passed through to lowered instructions.</summary>
    public CpuOperand? MemoryOperand => _memoryOperand;

    public bool IsValid =>
        Kind switch
        {
            CpuConditionTermKind.Number => _name is null && _memoryForm is null && _memoryOperand is null && (Literal is null || (Literal.IsValid && Literal.Value == Number)),
            CpuConditionTermKind.Name => !string.IsNullOrWhiteSpace(_name) && Literal is null && _memoryForm is null && _memoryOperand is null,
            CpuConditionTermKind.CurrentAddress => _name is null && Number == 0 && Literal is null && _memoryForm is null && _memoryOperand is null,
            CpuConditionTermKind.MemoryReference => _name is null && Number == 0 && Literal is null && !string.IsNullOrWhiteSpace(_memoryForm) && _memoryOperand is not null && _memoryOperand.IsValid,
            CpuConditionTermKind.BitTest => Literal is null && ((!string.IsNullOrWhiteSpace(_name) && _memoryForm is null && _memoryOperand is null) || (_name is null && !string.IsNullOrWhiteSpace(_memoryForm) && _memoryOperand is not null && _memoryOperand.IsValid)),
            CpuConditionTermKind.PreDecrement or CpuConditionTermKind.PreIncrement => Number == 0 && Literal is null && ((!string.IsNullOrWhiteSpace(_name) && _memoryForm is null && _memoryOperand is null) || (_name is null && !string.IsNullOrWhiteSpace(_memoryForm) && _memoryOperand is not null && _memoryOperand.IsValid)),
            _ => false,
        };

    public static CpuConditionTerm FromNumber(uint number) => new(CpuConditionTermKind.Number, number, null, null);

    public static CpuConditionTerm FromNumber(uint number, CpuOperandLiteral literal)
    {
        ArgumentNullException.ThrowIfNull(literal);
        return new(CpuConditionTermKind.Number, number, null, literal);
    }

    public static CpuConditionTerm FromName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return new CpuConditionTerm(CpuConditionTermKind.Name, 0, name, null);
    }

    public static CpuConditionTerm CurrentAddress() => new(CpuConditionTermKind.CurrentAddress, 0, null, null);

    public static CpuConditionTerm MemoryReference(string memoryForm, CpuOperand memoryOperand)
    {
        ArgumentNullException.ThrowIfNull(memoryForm);
        ArgumentNullException.ThrowIfNull(memoryOperand);
        return new CpuConditionTerm(CpuConditionTermKind.MemoryReference, 0, null, null, memoryForm, memoryOperand);
    }

    public static CpuConditionTerm BitTestRegister(uint bitNumber, string registerName)
    {
        ArgumentNullException.ThrowIfNull(registerName);
        return new CpuConditionTerm(CpuConditionTermKind.BitTest, bitNumber, registerName, null);
    }

    public static CpuConditionTerm BitTestMemory(uint bitNumber, string memoryForm, CpuOperand memoryOperand)
    {
        ArgumentNullException.ThrowIfNull(memoryForm);
        ArgumentNullException.ThrowIfNull(memoryOperand);
        return new CpuConditionTerm(CpuConditionTermKind.BitTest, bitNumber, null, null, memoryForm, memoryOperand);
    }

    public static CpuConditionTerm PreDecrementRegister(string registerName)
    {
        ArgumentNullException.ThrowIfNull(registerName);
        return new CpuConditionTerm(CpuConditionTermKind.PreDecrement, 0, registerName, null);
    }

    public static CpuConditionTerm PreDecrementMemory(string memoryForm, CpuOperand memoryOperand)
    {
        ArgumentNullException.ThrowIfNull(memoryForm);
        ArgumentNullException.ThrowIfNull(memoryOperand);
        return new CpuConditionTerm(CpuConditionTermKind.PreDecrement, 0, null, null, memoryForm, memoryOperand);
    }

    public static CpuConditionTerm PreIncrementRegister(string registerName)
    {
        ArgumentNullException.ThrowIfNull(registerName);
        return new CpuConditionTerm(CpuConditionTermKind.PreIncrement, 0, registerName, null);
    }

    public static CpuConditionTerm PreIncrementMemory(string memoryForm, CpuOperand memoryOperand)
    {
        ArgumentNullException.ThrowIfNull(memoryForm);
        ArgumentNullException.ThrowIfNull(memoryOperand);
        return new CpuConditionTerm(CpuConditionTermKind.PreIncrement, 0, null, null, memoryForm, memoryOperand);
    }

    public bool Equals(CpuConditionTerm? other)
    {
        if (other is null)
        {
            return false;
        }

        return Kind == other.Kind
            && Number == other.Number
            && string.Equals(_name, other._name, StringComparison.Ordinal)
            && (Literal is null ? other.Literal is null : Literal.Equals(other.Literal))
            && string.Equals(_memoryForm, other._memoryForm, StringComparison.Ordinal)
            && (_memoryOperand is null ? other._memoryOperand is null : _memoryOperand.Equals(other._memoryOperand));
    }

    public override bool Equals(object? obj) => obj is CpuConditionTerm other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, Number, _name, Literal, _memoryForm, _memoryOperand);

    public static bool operator ==(CpuConditionTerm? left, CpuConditionTerm? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuConditionTerm? left, CpuConditionTerm? right) => !(left == right);
}
