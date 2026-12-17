using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// Reads a language-neutral JSON CPU pack document (addendum §2.2) into an
/// authored <see cref="CpuPack"/> ready for <see cref="ICpuPackLoader.Resolve"/>.
/// Pure and CPU-agnostic: contains no CPU-specific names or opcodes.
/// </summary>
public interface ICpuPackJsonReader
{
    /// <summary>Parses one JSON pack document string into an authored <see cref="CpuPack"/>.</summary>
    CpuPack Read(string json);
}
