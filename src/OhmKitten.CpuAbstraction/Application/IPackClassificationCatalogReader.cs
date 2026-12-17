using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// Reads a language-neutral JSON appendix instruction classification catalog into a
/// <see cref="PackClassificationCatalog"/>. Completely CPU-agnostic.
/// </summary>
public interface IPackClassificationCatalogReader
{
    PackClassificationCatalog Read(string json);
}
