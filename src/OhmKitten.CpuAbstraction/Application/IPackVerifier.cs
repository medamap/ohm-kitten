using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// Runs one resolved pack's verification kit (addendum §4): assembles every
/// case through the supplied assembler port and matches bytes and diagnostics
/// against expectation. Pure and deterministic for a deterministic assembler;
/// the verifier itself performs no IO.
/// </summary>
public interface IPackVerifier
{
    /// <param name="pack">The resolved pack whose kit runs; never null.</param>
    /// <param name="assembler">The case assembler; never null.</param>
    PackVerificationReport Verify(ResolvedCpuPack pack, ICaseAssembler assembler);
}
