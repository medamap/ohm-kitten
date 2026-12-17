namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Port the verifier assembles each case through. The session (M5) supplies the real assembler; tests supply stubs. Calls must be pure and deterministic for the same inputs.</summary>
public interface ICaseAssembler
{
    /// <param name="sourceFragment">One case's source fragment; never null.</param>
    CaseAssemblyResult AssembleCase(string sourceFragment);
}
