namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One condition pattern of the descent table (refinements §C): which generic
/// conditions one lowering rule fires on. Supports register/memory comparisons
/// against immediates, zero literals, or registers (optionally with DEC/INC
/// pre-modification and generation constraints such as forbidden values or +1
/// adjustment), bare condition-code names, and BIT(n, target) predicates.
/// Logical operators (And/Or) never appear here: combining conditions is the
/// session's work, so triggers holding them are malformed.
/// </summary>
public sealed class ConditionLoweringTrigger : IEquatable<ConditionLoweringTrigger>
{
    private readonly string? _leftFixedRegister;
    private readonly string? _leftMemoryForm;
    private readonly string? _rightFixedRegister;
    private readonly string? _rightExcludedRegister;
    private readonly string? _bareConditionName;
    private readonly string[] _excludedLeftRegisters;

    private ConditionLoweringTrigger(
        ConditionLoweringTriggerKind kind,
        CpuConditionOperator @operator,
        int leftWidthBits,
        string? leftFixedRegister,
        int rightWidthBits,
        string? bareConditionName,
        ConditionLoweringLeftModifier leftModifier = ConditionLoweringLeftModifier.None,
        string? leftMemoryForm = null,
        ConditionLoweringRightKind rightKind = ConditionLoweringRightKind.Immediate,
        string? rightFixedRegister = null,
        string? rightExcludedRegister = null,
        int rightImmediateDelta = 0,
        uint? forbiddenRightValue = null,
        uint? bitCompareValue = null,
        IReadOnlyList<string>? excludedLeftRegisters = null)
    {
        Kind = kind;
        Operator = @operator;
        LeftWidthBits = leftWidthBits;
        _leftFixedRegister = leftFixedRegister;
        RightWidthBits = rightWidthBits;
        _bareConditionName = bareConditionName;
        LeftModifier = leftModifier;
        _leftMemoryForm = leftMemoryForm;
        RightKind = rightKind;
        _rightFixedRegister = rightFixedRegister;
        _rightExcludedRegister = rightExcludedRegister;
        RightImmediateDelta = rightImmediateDelta;
        ForbiddenRightValue = forbiddenRightValue;
        BitCompareValue = bitCompareValue;
        _excludedLeftRegisters = CopyStrings(excludedLeftRegisters);
    }

    public ConditionLoweringTriggerKind Kind { get; }

    /// <summary>The comparison operator; meaningful for comparison and bit-test triggers.</summary>
    public CpuConditionOperator Operator { get; }

    /// <summary>The left register width in bits; meaningful for register comparison and bit-test triggers.</summary>
    public int LeftWidthBits { get; }

    /// <summary>The only left register this trigger accepts, or null for any register of the width.</summary>
    public string? LeftFixedRegister => _leftFixedRegister;

    /// <summary>Optional pre-modification (DEC/INC) on the left operand.</summary>
    public ConditionLoweringLeftModifier LeftModifier { get; }

    /// <summary>Memory addressing form tag (e.g. "(HL)", "(BC)", "(DE)", "(nn)", "(IX+d)", "(IY+d)") when the left operand is a memory reference; null for registers.</summary>
    public string? LeftMemoryForm => _leftMemoryForm;

    /// <summary>What kind of right operand the comparison trigger matches.</summary>
    public ConditionLoweringRightKind RightKind { get; }

    /// <summary>The right immediate/register width in bits (8 or 16); meaningful for comparison triggers.</summary>
    public int RightWidthBits { get; }

    /// <summary>Optional fixed right register when RightKind is Register.</summary>
    public string? RightFixedRegister => _rightFixedRegister;

    /// <summary>Optional excluded right register when RightKind is Register (e.g. "A" per manual).</summary>
    public string? RightExcludedRegister => _rightExcludedRegister;

    /// <summary>Optional delta added to the right immediate before emitting (e.g. +1 for &lt;= and &gt;).</summary>
    public int RightImmediateDelta { get; }

    /// <summary>Optional forbidden right immediate value (e.g. 0xFF for 8-bit &lt;=/&gt;, 0xFFFF for 16-bit &lt;=/&gt;); matching produces OHM-GEN-003.</summary>
    public uint? ForbiddenRightValue { get; }

    /// <summary>Expected comparison value (0 or 1) for BitTest triggers.</summary>
    public uint? BitCompareValue { get; }

    /// <summary>Registers excluded from an open left-register match (e.g. IXH/IXL/IYH/IYL for BIT).</summary>
    public IReadOnlyList<string> ExcludedLeftRegisters => _excludedLeftRegisters;

    /// <summary>The bare condition-code name; meaningful for bare-condition triggers only.</summary>
    public string? BareConditionName => _bareConditionName;

    public bool IsValid
    {
        get
        {
            for (var i = 0; i < _excludedLeftRegisters.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(_excludedLeftRegisters[i]))
                {
                    return false;
                }
            }

            return Kind switch
            {
                ConditionLoweringTriggerKind.Comparison => IsComparisonOperator(Operator)
                    && ((_leftMemoryForm is null && LeftWidthBits > 0 && (_leftFixedRegister is null || !string.IsNullOrWhiteSpace(_leftFixedRegister)))
                        || (!string.IsNullOrWhiteSpace(_leftMemoryForm) && _leftFixedRegister is null && LeftWidthBits >= 0))
                    && RightWidthBits is 8 or 16
                    && (_rightFixedRegister is null || !string.IsNullOrWhiteSpace(_rightFixedRegister))
                    && (_rightExcludedRegister is null || !string.IsNullOrWhiteSpace(_rightExcludedRegister))
                    && (RightKind == ConditionLoweringRightKind.Register || (_rightFixedRegister is null && _rightExcludedRegister is null))
                    && _bareConditionName is null
                    && BitCompareValue is null,
                ConditionLoweringTriggerKind.BareCondition => !string.IsNullOrWhiteSpace(_bareConditionName)
                    && _leftFixedRegister is null
                    && _leftMemoryForm is null
                    && LeftModifier == ConditionLoweringLeftModifier.None
                    && BitCompareValue is null,
                ConditionLoweringTriggerKind.BitTest => Operator is CpuConditionOperator.Equal or CpuConditionOperator.NotEqual
                    && BitCompareValue is 0 or 1
                    && ((_leftMemoryForm is null && LeftWidthBits > 0 && (_leftFixedRegister is null || !string.IsNullOrWhiteSpace(_leftFixedRegister)))
                        || (!string.IsNullOrWhiteSpace(_leftMemoryForm) && _leftFixedRegister is null))
                    && _bareConditionName is null,
                _ => false,
            };
        }
    }

    /// <summary>Matches one register-against-number comparison shape (OHM-0023 compatible).</summary>
    public static ConditionLoweringTrigger Comparison(
        CpuConditionOperator @operator,
        int leftWidthBits,
        string? leftFixedRegister,
        int rightWidthBits) =>
        new(ConditionLoweringTriggerKind.Comparison, @operator, leftWidthBits, leftFixedRegister, rightWidthBits, null);

    /// <summary>Matches a general comparison shape with optional pre-modification, memory left operand, right kind, and constraints.</summary>
    public static ConditionLoweringTrigger Comparison(
        CpuConditionOperator @operator,
        int leftWidthBits,
        string? leftFixedRegister,
        string? leftMemoryForm,
        ConditionLoweringLeftModifier leftModifier,
        ConditionLoweringRightKind rightKind,
        int rightWidthBits,
        string? rightFixedRegister = null,
        string? rightExcludedRegister = null,
        int rightImmediateDelta = 0,
        uint? forbiddenRightValue = null,
        IReadOnlyList<string>? excludedLeftRegisters = null) =>
        new(
            ConditionLoweringTriggerKind.Comparison,
            @operator,
            leftWidthBits,
            leftFixedRegister,
            rightWidthBits,
            null,
            leftModifier,
            leftMemoryForm,
            rightKind,
            rightFixedRegister,
            rightExcludedRegister,
            rightImmediateDelta,
            forbiddenRightValue,
            null,
            excludedLeftRegisters);

    /// <summary>Matches one bare condition-code leaf.</summary>
    public static ConditionLoweringTrigger BareCondition(string conditionName)
    {
        ArgumentNullException.ThrowIfNull(conditionName);
        return new(ConditionLoweringTriggerKind.BareCondition, default, 0, null, 0, conditionName);
    }

    /// <summary>Matches one BIT(n, target) = 0 / = 1 / &lt;&gt; 0 / &lt;&gt; 1 condition.</summary>
    public static ConditionLoweringTrigger BitTest(
        CpuConditionOperator @operator,
        uint bitCompareValue,
        int leftWidthBits,
        string? leftFixedRegister,
        string? leftMemoryForm = null,
        IReadOnlyList<string>? excludedLeftRegisters = null) =>
        new(
            ConditionLoweringTriggerKind.BitTest,
            @operator,
            leftWidthBits,
            leftFixedRegister,
            0,
            null,
            ConditionLoweringLeftModifier.None,
            leftMemoryForm,
            ConditionLoweringRightKind.Immediate,
            null,
            null,
            0,
            null,
            bitCompareValue,
            excludedLeftRegisters);

    public bool Equals(ConditionLoweringTrigger? other)
    {
        if (other is null)
        {
            return false;
        }

        if (Kind != other.Kind
            || Operator != other.Operator
            || LeftWidthBits != other.LeftWidthBits
            || !string.Equals(_leftFixedRegister, other._leftFixedRegister, StringComparison.Ordinal)
            || LeftModifier != other.LeftModifier
            || !string.Equals(_leftMemoryForm, other._leftMemoryForm, StringComparison.Ordinal)
            || RightKind != other.RightKind
            || RightWidthBits != other.RightWidthBits
            || !string.Equals(_rightFixedRegister, other._rightFixedRegister, StringComparison.Ordinal)
            || !string.Equals(_rightExcludedRegister, other._rightExcludedRegister, StringComparison.Ordinal)
            || RightImmediateDelta != other.RightImmediateDelta
            || ForbiddenRightValue != other.ForbiddenRightValue
            || BitCompareValue != other.BitCompareValue
            || !string.Equals(_bareConditionName, other._bareConditionName, StringComparison.Ordinal)
            || _excludedLeftRegisters.Length != other._excludedLeftRegisters.Length)
        {
            return false;
        }

        for (var i = 0; i < _excludedLeftRegisters.Length; i++)
        {
            if (!string.Equals(_excludedLeftRegisters[i], other._excludedLeftRegisters[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is ConditionLoweringTrigger other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(Operator);
        hash.Add(LeftWidthBits);
        hash.Add(_leftFixedRegister);
        hash.Add(LeftModifier);
        hash.Add(_leftMemoryForm);
        hash.Add(RightKind);
        hash.Add(RightWidthBits);
        hash.Add(_rightFixedRegister);
        hash.Add(_rightExcludedRegister);
        hash.Add(RightImmediateDelta);
        hash.Add(ForbiddenRightValue);
        hash.Add(BitCompareValue);
        hash.Add(_bareConditionName);
        for (var i = 0; i < _excludedLeftRegisters.Length; i++)
        {
            hash.Add(_excludedLeftRegisters[i]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(ConditionLoweringTrigger? left, ConditionLoweringTrigger? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ConditionLoweringTrigger? left, ConditionLoweringTrigger? right) => !(left == right);

    private static bool IsComparisonOperator(CpuConditionOperator @operator) =>
        @operator is CpuConditionOperator.Equal
            or CpuConditionOperator.NotEqual
            or CpuConditionOperator.Less
            or CpuConditionOperator.LessOrEqual
            or CpuConditionOperator.Greater
            or CpuConditionOperator.GreaterOrEqual;

    private static string[] CopyStrings(IReadOnlyList<string>? source)
    {
        if (source is null || source.Count == 0)
        {
            return Array.Empty<string>();
        }

        var copy = new string[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            copy[i] = source[i];
        }

        return copy;
    }
}
