namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Encoder-plugin escape hatch (addendum §2.4): converts specific instruction
/// node sequences to bytes only where declarative rules cannot express an
/// irregular encoding. Pure, deterministic, and IO-free. The size invariant
/// holds for plugins too: pass-1 size and pass-2 emission travel the same path.
/// A pack that leans mostly on plugins signals schema weakness, not success.
/// </summary>
public interface IEncoderPlugin
{
    /// <summary>The plugin identifier packs reference; never null or blank.</summary>
    string PluginId { get; }

    /// <summary>Whether this plugin handles the given node under the given pack.</summary>
    bool CanEncode(CpuInstructionNode node, ResolvedCpuPack pack);

    /// <summary>Pass-1 size query: the bytes <see cref="Encode"/> will emit for the same inputs.</summary>
    int GetSizeBytes(CpuInstructionNode node, CpuResolvedOperands operands, ResolvedCpuPack pack, CpuAssemblyState state);

    /// <summary>Pass-2 emission: the instruction's bytes.</summary>
    PackEncodeResult Encode(CpuInstructionNode node, CpuResolvedOperands operands, ResolvedCpuPack pack, CpuAssemblyState state);
}
