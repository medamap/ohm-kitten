using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.Composition;

/// <summary>Creates an assembler from a self-contained CPU pack for hosts without CPU dependencies.</summary>
public static class CpuPackAssemblerFactory
{
    public static OhmAssembler Create(string packJson)
    {
        using var provider = new ServiceCollection().AddCpuAbstraction().BuildServiceProvider();
        var pack = provider.GetRequiredService<ICpuPackJsonReader>().Read(packJson);
        var result = provider.GetRequiredService<ICpuPackLoader>().Resolve(pack, Array.Empty<CpuPack>());
        if (!result.Success || result.Resolved is null)
        {
            throw new InvalidOperationException(string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        }

        return OhmAssembler.Create(builder => builder.AddCpuPack(result.Resolved));
    }
}
