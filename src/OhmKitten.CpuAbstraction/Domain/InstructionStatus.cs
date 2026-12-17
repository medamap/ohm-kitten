namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>State classification of an instruction definition, including undefined and unofficial instructions (instruction ticket item 5). Deliberately not a permit/forbid bit: revision-dependent and unstable instructions stay distinguishable.</summary>
public enum InstructionStatus
{
    /// <summary>Officially documented instruction.</summary>
    Documented = 0,

    /// <summary>Reserved by the vendor; no defined behavior.</summary>
    VendorReserved = 1,

    /// <summary>Undocumented but empirically stable across observed revisions.</summary>
    EmpiricallyStable = 2,

    /// <summary>Behavior depends on the CPU revision; see the applicable revisions.</summary>
    RevisionDependent = 3,

    /// <summary>Observed but unstable; behavior varies beyond revision differences.</summary>
    Unstable = 4,

    /// <summary>Traps or faults rather than executing.</summary>
    Trap = 5,
}
