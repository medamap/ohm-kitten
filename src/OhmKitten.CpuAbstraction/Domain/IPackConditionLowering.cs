namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Pack-driven condition lowering: the reinterpretation of design v1.0 §4.1
/// ICpuConditionLowering. Lowers one generic structured condition into a
/// condition-check plus branch instruction sequence using the pack's condition
/// descent tables and E7 range rules. Pure, deterministic, and IO-free; the
/// branch policy and the lowering site (addresses, target symbol, source
/// provenance) arrive as arguments.
/// </summary>
public interface IPackConditionLowering
{
    PackLoweringResult Lower(CpuConditionNode condition, CpuBranchPolicy policy, ResolvedCpuPack pack, CpuAssemblyState state, PackLoweringSite site);
}
