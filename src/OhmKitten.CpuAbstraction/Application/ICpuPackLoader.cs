using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// Resolves one authored pack into its fully resolved form: format check,
/// inheritance-chain resolution over caller-supplied packs, delta application,
/// schema validation, and subset-default assignment (E9). Pure, deterministic,
/// and IO-free; callers supply every pack as data and the search path order
/// decides ties.
/// </summary>
public interface ICpuPackLoader
{
    /// <param name="pack">The pack to resolve; never null.</param>
    /// <param name="searchPath">Candidate base packs in lookup order; never null.</param>
    PackLoadResult Resolve(CpuPack pack, IReadOnlyList<CpuPack> searchPath);
}
