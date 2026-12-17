using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OhmKitten.Linker.Domain;

namespace OhmKitten.Linker.Application;

/// <summary>Registers the Linker application services.</summary>
public static class LinkerServiceCollectionExtensions
{
    /// <summary>Adds the linker and its default fixup evaluator to the service collection once.</summary>
    /// <param name="services">The service collection to update.</param>
    /// <returns>The same service collection for fluent composition.</returns>
    public static IServiceCollection AddLinker(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IFixupExpressionEvaluator, SymbolNameFixupEvaluator>();
        services.TryAddSingleton<ILinker, Linker>();
        return services;
    }
}
