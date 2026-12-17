namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One notation-dependent optimization rule kept separate from instruction definitions (E6, refinements §C): when the trigger instruction's operand at the trigger index holds the required value spelled per the notation condition, the instruction rewrites to the replacement, keeping the other operands in order.</summary>
public sealed class NotationOptimizationRule : IEquatable<NotationOptimizationRule>
{
    private readonly string? _name;

    public NotationOptimizationRule(
        string name,
        InstructionReference trigger,
        int triggerOperandIndex,
        int requiredValue,
        LiteralNotationCondition notation,
        InstructionReference replacement)
        : this(name, trigger, triggerOperandIndex, requiredValue, notation, replacement, null)
    {
    }

    public NotationOptimizationRule(
        string name,
        InstructionReference trigger,
        int triggerOperandIndex,
        int requiredValue,
        LiteralNotationCondition notation,
        InstructionReference replacement,
        SynthesisSequence? replacementExpansion)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(notation);

        _name = name;
        Trigger = trigger;
        TriggerOperandIndex = triggerOperandIndex;
        RequiredValue = requiredValue;
        Notation = notation;
        Replacement = replacement;
        ReplacementExpansion = replacementExpansion;
    }

    public string Name => _name ?? string.Empty;

    /// <summary>The exact instruction pattern this rule rewrites (mnemonic plus pattern index, the same pointer synthesis steps use).</summary>
    public InstructionReference Trigger { get; }

    public int TriggerOperandIndex { get; }

    public int RequiredValue { get; }

    public LiteralNotationCondition Notation { get; }

    /// <summary>The instruction pattern the trigger rewrites to when <see cref="ReplacementExpansion"/> is null, receiving the trigger operands minus the trigger operand.</summary>
    public InstructionReference Replacement { get; }

    /// <summary>Optional multi-step or fixed-register synthesis sequence emitted instead of <see cref="Replacement"/> when this rule fires (recursively encoded; no raw bytes).</summary>
    public SynthesisSequence? ReplacementExpansion { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(_name)
        && Trigger.IsValid
        && (ReplacementExpansion is not null ? ReplacementExpansion.IsValid : Replacement.IsValid)
        && TriggerOperandIndex >= 0
        && RequiredValue >= 0
        && Notation.IsValid;

    public bool Equals(NotationOptimizationRule? other)
    {
        if (other is null)
        {
            return false;
        }

        return string.Equals(_name, other._name, StringComparison.Ordinal)
            && Trigger.Equals(other.Trigger)
            && TriggerOperandIndex == other.TriggerOperandIndex
            && RequiredValue == other.RequiredValue
            && Notation.Equals(other.Notation)
            && Replacement.Equals(other.Replacement)
            && Equals(ReplacementExpansion, other.ReplacementExpansion);
    }

    public override bool Equals(object? obj) => obj is NotationOptimizationRule other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(
        _name,
        Trigger,
        TriggerOperandIndex,
        RequiredValue,
        Notation,
        Replacement,
        ReplacementExpansion);

    public static bool operator ==(NotationOptimizationRule? left, NotationOptimizationRule? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(NotationOptimizationRule? left, NotationOptimizationRule? right) => !(left == right);
}
