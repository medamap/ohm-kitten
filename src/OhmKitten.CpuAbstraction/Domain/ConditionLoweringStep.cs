namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One ordered template of a lowering rule's check sequence. A step with a
/// target emits that instruction with bound operands; a step without a target
/// emits the rule's selected branch at that position (multi-branch rules such
/// as split-word compares chain several). Branch steps carry no arguments:
/// the rule's branch selection fills the condition and the target. A branch
/// step either skips to the sequence target or, when chained, to the next
/// branch position (the last position's chain degenerates to the skip).
/// </summary>
public sealed class ConditionLoweringStep : IEquatable<ConditionLoweringStep>
{
    private readonly ConditionLoweringArgument[] _arguments;

    public ConditionLoweringStep(InstructionReference? target, IReadOnlyList<ConditionLoweringArgument> arguments)
        : this(target, arguments, false, false, null)
    {
    }

    public ConditionLoweringStep(InstructionReference? target, IReadOnlyList<ConditionLoweringArgument> arguments, bool chainToNext)
        : this(target, arguments, chainToNext, false, null)
    {
    }

    public ConditionLoweringStep(
        InstructionReference? target,
        IReadOnlyList<ConditionLoweringArgument> arguments,
        bool chainToNext,
        bool chainToFallThrough,
        string? branchConditionOverride,
        InstructionReference? stepRelativeBranch = null,
        InstructionReference? stepAbsoluteBranch = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        Target = target;
        _arguments = CopyOf(arguments);
        ChainToNext = chainToNext;
        ChainToFallThrough = chainToFallThrough;
        BranchConditionOverride = branchConditionOverride;
        StepRelativeBranch = stepRelativeBranch;
        StepAbsoluteBranch = stepAbsoluteBranch;
    }

    /// <summary>The instruction to emit, or null for the rule's branch at this position.</summary>
    public InstructionReference? Target { get; }

    public IReadOnlyList<ConditionLoweringArgument> Arguments => _arguments;

    /// <summary>True for branch positions (no target, no arguments).</summary>
    public bool IsBranch => Target is null;

    /// <summary>True when this branch position chains to the next branch position instead of the skip target. Check steps never chain.</summary>
    public bool ChainToNext { get; }

    /// <summary>True when this branch position short-circuits to the fall-through label right after the condition sequence (e.g. 16-bit &lt;&gt; high-byte mismatch).</summary>
    public bool ChainToFallThrough { get; }

    /// <summary>Optional branch condition code override for this specific branch position; null uses the rule's BranchCondition.</summary>
    public string? BranchConditionOverride { get; }

    /// <summary>Optional step-specific relative branch form when BranchConditionOverride requires a different pattern.</summary>
    public InstructionReference? StepRelativeBranch { get; }

    /// <summary>Optional step-specific absolute branch form when BranchConditionOverride requires a different pattern.</summary>
    public InstructionReference? StepAbsoluteBranch { get; }

    public bool IsValid
    {
        get
        {
            if (Target is null)
            {
                return _arguments.Length == 0
                    && !(ChainToNext && ChainToFallThrough)
                    && (BranchConditionOverride is null || !string.IsNullOrWhiteSpace(BranchConditionOverride))
                    && (!StepRelativeBranch.HasValue || StepRelativeBranch.Value.IsValid)
                    && (!StepAbsoluteBranch.HasValue || StepAbsoluteBranch.Value.IsValid);
            }

            if (!Target.Value.IsValid || ChainToNext || ChainToFallThrough || BranchConditionOverride is not null || StepRelativeBranch.HasValue || StepAbsoluteBranch.HasValue)
            {
                return false;
            }

            for (var index = 0; index < _arguments.Length; index++)
            {
                if (_arguments[index] is null || !_arguments[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(ConditionLoweringStep? other)
    {
        if (other is null
            || !Nullable.Equals(Target, other.Target)
            || ChainToNext != other.ChainToNext
            || ChainToFallThrough != other.ChainToFallThrough
            || !string.Equals(BranchConditionOverride, other.BranchConditionOverride, StringComparison.Ordinal)
            || _arguments.Length != other._arguments.Length)
        {
            return false;
        }

        for (var index = 0; index < _arguments.Length; index++)
        {
            if (!_arguments[index].Equals(other._arguments[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is ConditionLoweringStep other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Target);
        hash.Add(ChainToNext);
        hash.Add(ChainToFallThrough);
        hash.Add(BranchConditionOverride);
        for (var index = 0; index < _arguments.Length; index++)
        {
            hash.Add(_arguments[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(ConditionLoweringStep? left, ConditionLoweringStep? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(ConditionLoweringStep? left, ConditionLoweringStep? right) => !(left == right);

    private static ConditionLoweringArgument[] CopyOf(IReadOnlyList<ConditionLoweringArgument> source)
    {
        var copy = new ConditionLoweringArgument[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
