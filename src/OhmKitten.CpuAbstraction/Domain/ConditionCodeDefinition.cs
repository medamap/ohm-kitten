namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One condition code of a pack's condition code set (design v1.0 §4.1 static definition).</summary>
public readonly struct ConditionCodeDefinition : IEquatable<ConditionCodeDefinition>
{
    private readonly string? _name;

    public ConditionCodeDefinition(string name, int code)
    {
        ArgumentNullException.ThrowIfNull(name);

        _name = name;
        Code = code;
    }

    public string Name => _name ?? string.Empty;

    public int Code { get; }

    public bool IsValid => !string.IsNullOrWhiteSpace(_name);

    public bool Equals(ConditionCodeDefinition other) =>
        string.Equals(_name, other._name, StringComparison.Ordinal) && Code == other.Code;

    public override bool Equals(object? obj) => obj is ConditionCodeDefinition other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_name, Code);

    public override string ToString() => Name;

    public static bool operator ==(ConditionCodeDefinition left, ConditionCodeDefinition right) => left.Equals(right);

    public static bool operator !=(ConditionCodeDefinition left, ConditionCodeDefinition right) => !left.Equals(right);
}
