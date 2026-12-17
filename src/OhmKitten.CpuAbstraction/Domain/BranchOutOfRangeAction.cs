namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>How an out-of-range relative branch is handled (E7).</summary>
public enum BranchOutOfRangeAction
{
    /// <summary>Diagnose the branch as out of range.</summary>
    Error = 0,

    /// <summary>Fall back to the rule's fallback branch kind (such as an absolute branch).</summary>
    Fallback = 1,
}
