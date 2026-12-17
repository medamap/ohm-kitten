using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>Registers the CpuAbstraction application services.</summary>
public static class CpuAbstractionServiceCollectionExtensions
{
    /// <summary>Adds the CPU pack loader, pack verifier, pack statement parser, pack encoder, and pack condition lowering to the service collection once.</summary>
    /// <param name="services">The service collection to update.</param>
    /// <returns>The same service collection for fluent composition.</returns>
    public static IServiceCollection AddCpuAbstraction(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<ICpuPackLoader, CpuPackLoader>();
        services.TryAddSingleton<ICpuPackJsonReader, CpuPackJsonReader>();
        services.TryAddSingleton<IPackClassificationCatalogReader, PackClassificationCatalogReader>();
        services.TryAddSingleton<IPackVerifier, PackVerifier>();
        services.TryAddSingleton<IPackStatementParser, PackStatementParser>();
        services.TryAddSingleton<IPackEncoder, PackEncoder>();
        services.TryAddSingleton<IPackConditionLowering, PackConditionLowering>();
        return services;
    }
}
