namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Branch policy the session passes into condition lowering (design v1.0 §4.1: the policy arrives as an argument).</summary>
public enum CpuBranchPolicy
{
    /// <summary>Require relative branches; an out-of-range skip is OHM-GEN-004 (conditions without a relative form still take the absolute form).</summary>
    Relative = 0,

    /// <summary>Emit absolute branches.</summary>
    Absolute = 1,

    /// <summary>Let the pack's E7 range rules decide: relative when every branch position reaches, else the rule's out-of-range action.</summary>
    Automatic = 2,
}
