namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Pack-driven encoding: the reinterpretation of design v1.0 §4.1 ICpuEncoder.
/// Encodes one instruction node with session-resolved operands into bytes.
/// Pure, deterministic, and IO-free. The size invariant holds: the pass-1 size
/// query and the pass-2 emission travel the same path, so
/// <see cref="GetSizeBytes"/> always equals the emitted byte count for the same
/// inputs, and both agree with the pack rule's size function.
/// </summary>
public interface IPackEncoder
{
    /// <summary>Pass-1 size query: the bytes <see cref="Encode"/> will emit for the same inputs.</summary>
    int GetSizeBytes(CpuInstructionNode node, CpuResolvedOperands operands, ResolvedCpuPack pack, CpuAssemblyState state);

    /// <summary>Pass-2 emission: the instruction's bytes.</summary>
    PackEncodeResult Encode(CpuInstructionNode node, CpuResolvedOperands operands, ResolvedCpuPack pack, CpuAssemblyState state);
}
