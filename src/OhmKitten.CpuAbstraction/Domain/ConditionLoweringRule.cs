namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One row of the condition descent table (refinements §C, addendum §2.1):
/// the condition pattern it fires on, the check-step templates it emits, the
/// skip-branch condition it names explicitly, and its relative and absolute
/// branch forms. The branch condition is data, never computed: the rule for
/// `=` names its skip condition (such as NZ) and the rule for `&lt;&gt;` names
/// its own (such as Z), so the interpreter inverts nothing. A missing relative
/// form means the condition has no relative branch (the PE/PO/M/P shape):
/// every policy then takes the absolute form. At least one form is present.
/// </summary>
public sealed class ConditionLoweringRule : IEquatable<ConditionLoweringRule>
{
    private readonly string? _name;
    private readonly string? _branchCondition;
    private readonly ConditionLoweringStep[] _checkSteps;

    public ConditionLoweringRule(
        string name,
        ConditionLoweringTrigger trigger,
        IReadOnlyList<ConditionLoweringStep> checkSteps,
        string branchCondition,
        InstructionReference? relativeBranch,
        InstructionReference? absoluteBranch)
        : this(name, trigger, checkSteps, branchCondition, relativeBranch, absoluteBranch, EvidenceConfidence.Unverified, null, null)
    {
    }

    public ConditionLoweringRule(
        string name,
        ConditionLoweringTrigger trigger,
        IReadOnlyList<ConditionLoweringStep> checkSteps,
        string branchCondition,
        InstructionReference? relativeBranch,
        InstructionReference? absoluteBranch,
        EvidenceConfidence confidence,
        string? trueBranchCondition = null,
        string? evidenceNote = null,
        InstructionReference? trueRelativeBranch = null,
        InstructionReference? trueAbsoluteBranch = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(checkSteps);
        ArgumentNullException.ThrowIfNull(branchCondition);

        _name = name;
        Trigger = trigger;
        _checkSteps = CopyOf(checkSteps);
        _branchCondition = branchCondition;
        RelativeBranch = relativeBranch;
        AbsoluteBranch = absoluteBranch;
        Confidence = confidence;
        TrueBranchCondition = trueBranchCondition;
        EvidenceNote = evidenceNote;
        TrueRelativeBranch = trueRelativeBranch;
        TrueAbsoluteBranch = trueAbsoluteBranch;
    }

    public string Name => _name ?? string.Empty;

    public ConditionLoweringTrigger Trigger { get; }

    /// <summary>The ordered check templates (branch positions included); possibly empty for branch-only rules.</summary>
    public IReadOnlyList<ConditionLoweringStep> CheckSteps => _checkSteps;

    /// <summary>The skip-branch condition (when the condition is false), named explicitly as data.</summary>
    public string BranchCondition => _branchCondition ?? string.Empty;

    /// <summary>The relative branch form, or null when the condition has none.</summary>
    public InstructionReference? RelativeBranch { get; }

    /// <summary>The absolute branch form, or null when the pack leaves it unevidenced.</summary>
    public InstructionReference? AbsoluteBranch { get; }

    /// <summary>Evidence rating for this lowering rule (Documented / Corroborated / Unverified).</summary>
    public EvidenceConfidence Confidence { get; }

    /// <summary>Optional branch condition when branching on true (used by OR short-circuit and WHILE post-test); named explicitly as data.</summary>
    public string? TrueBranchCondition { get; }

    /// <summary>Optional relative branch form for BranchOnTrue when the pack uses condition-specific instruction patterns; null reuses RelativeBranch.</summary>
    public InstructionReference? TrueRelativeBranch { get; }

    /// <summary>Optional absolute branch form for BranchOnTrue when the pack uses condition-specific instruction patterns; null reuses AbsoluteBranch.</summary>
    public InstructionReference? TrueAbsoluteBranch { get; }

    /// <summary>Optional human-readable evidence citation.</summary>
    public string? EvidenceNote { get; }

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_name)
                || !Trigger.IsValid
                || string.IsNullOrWhiteSpace(_branchCondition)
                || (TrueBranchCondition is not null && string.IsNullOrWhiteSpace(TrueBranchCondition))
                || (RelativeBranch is null && AbsoluteBranch is null)
                || (RelativeBranch.HasValue && !RelativeBranch.Value.IsValid)
                || (AbsoluteBranch.HasValue && !AbsoluteBranch.Value.IsValid)
                || (TrueRelativeBranch.HasValue && !TrueRelativeBranch.Value.IsValid)
                || (TrueAbsoluteBranch.HasValue && !TrueAbsoluteBranch.Value.IsValid))
            {
                return false;
            }

            for (var index = 0; index < _checkSteps.Length; index++)
            {
                if (_checkSteps[index] is null || !_checkSteps[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(ConditionLoweringRule? other)
    {
        if (other is null
            || !string.Equals(_name, other._name, StringComparison.Ordinal)
            || !Trigger.Equals(other.Trigger)
            || !string.Equals(_branchCondition, other._branchCondition, StringComparison.Ordinal)
            || !Nullable.Equals(RelativeBranch, other.RelativeBranch)
            || !Nullable.Equals(AbsoluteBranch, other.AbsoluteBranch)
            || Confidence != other.Confidence
            || !string.Equals(TrueBranchCondition, other.TrueBranchCondition, StringComparison.Ordinal)
            || !string.Equals(EvidenceNote, other.EvidenceNote, StringComparison.Ordinal)
            || _checkSteps.Length != other._checkSteps.Length)
        {
            return false;
        }

        for (var index = 0; index < _checkSteps.Length; index++)
        {
            if (!_checkSteps[index].Equals(other._checkSteps[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is ConditionLoweringRule other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_name);
        hash.Add(Trigger);
        hash.Add(_branchCondition);
        hash.Add(RelativeBranch);
        hash.Add(AbsoluteBranch);
        hash.Add(Confidence);
        hash.Add(TrueBranchCondition);
        hash.Add(EvidenceNote);
        for (var index = 0; index < _checkSteps.Length; index++)
        {
            hash.Add(_checkSteps[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(ConditionLoweringRule? left, ConditionLoweringRule? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ConditionLoweringRule? left, ConditionLoweringRule? right) => !(left == right);

    private static ConditionLoweringStep[] CopyOf(IReadOnlyList<ConditionLoweringStep> source)
    {
        var copy = new ConditionLoweringStep[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
