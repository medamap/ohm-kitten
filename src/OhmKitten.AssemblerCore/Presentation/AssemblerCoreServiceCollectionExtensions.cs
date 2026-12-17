using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OhmKitten.AssemblerCore.Application;

namespace OhmKitten.AssemblerCore.Presentation;

/// <summary>Registers the AssemblerCore public facade, session orchestrator, and their implementations.</summary>
public static class AssemblerCoreServiceCollectionExtensions
{
    /// <summary>Adds the AssemblerCore facade and session orchestrator to the service collection once.</summary>
    /// <param name="services">The service collection to update.</param>
    /// <returns>The same service collection for fluent composition.</returns>
    public static IServiceCollection AddAssemblerCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IAssemblerFacade, AssemblerFacade>();
        services.TryAddSingleton<IAssemblySession, AssemblySession>();
        return services;
    }
}
