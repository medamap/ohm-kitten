namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Delta item kinds for base-plus-delta inheritance (E3, addendum §2.3). The first five are the named kinds; the rest close the "etc." over the remaining pack tables.</summary>
public enum DeltaKind
{
    /// <summary>Add one instruction definition.</summary>
    AddInstruction = 0,

    /// <summary>Remove one inherited instruction definition.</summary>
    RemoveInstruction = 1,

    /// <summary>Replace one inherited instruction definition.</summary>
    OverrideInstruction = 2,

    /// <summary>Add one register definition.</summary>
    AddRegister = 3,

    /// <summary>Add one addressing mode.</summary>
    AddMode = 4,

    /// <summary>Add one assembler state variable.</summary>
    AddStateVariable = 5,

    /// <summary>Add one state transition.</summary>
    AddTransition = 6,

    /// <summary>Add one notation-dependent optimization rule.</summary>
    AddOptimizationRule = 7,

    /// <summary>Add one branch range rule.</summary>
    AddBranchRule = 8,

    /// <summary>Add one CPU-specific diagnostic.</summary>
    AddDiagnostic = 9,

    /// <summary>Add one dialect mapping.</summary>
    AddDialectMapping = 10,

    /// <summary>Declare one instruction subset.</summary>
    AddSubset = 11,

    /// <summary>Add one condition lowering rule.</summary>
    AddLoweringRule = 12,
}
