using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Presentation;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Library.Domain;
using OhmKitten.Library.Infrastructure;
using OhmKitten.Linker.Application;
using OhmKitten.Linker.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using OhmKitten.Syntax.Application;

namespace OhmKitten.Composition;

/// <summary>
/// Composition-root DI registration that wires all responsibility assemblies
/// together behind <see cref="IAssemblySession"/>, <see cref="ILinker"/>, and
/// <see cref="ILibrarian"/> (design v1.0 §2.3).
/// </summary>
public static class CompositionServiceCollectionExtensions
{
    /// <summary>
    /// Registers every responsibility assembly plus the cross-responsibility
    /// composition adapters (Syntax-backed fixup evaluator, ObjectIO-backed
    /// library codec, ObjectIO-backed listing renderer, and pack-driven
    /// two-pass session engine).
    /// </summary>
    public static IServiceCollection AddOhmComposition(
        this IServiceCollection services,
        IEnumerable<ResolvedCpuPack>? cpuPacks = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddAssemblerCore();
        services.AddSyntax();
        services.AddCpuAbstraction();
        services.AddObjectIO();
        services.AddLinker();
        services.AddLibrary();

        // Replace default single-symbol fixup evaluator with Syntax-backed evaluator (OHM-0027 handoff)
        services.Replace(ServiceDescriptor.Singleton<IFixupExpressionEvaluator, SyntaxFixupExpressionEvaluator>());

        // Wire ObjectIO-backed SourceObject codec for Library (OHM-0028 handoff)
        services.TryAddSingleton<ISourceObjectCodec, ObjectIOSourceObjectCodec>();

        // Wire ObjectIO-backed listing renderer, Linker-backed image placer, and pack-driven two-pass engine
        services.TryAddSingleton<ISessionListingRenderer, ObjectIOSessionListingRenderer>();
        services.TryAddSingleton<ISessionImagePlacer, LinkerSessionImagePlacer>();
        services.TryAddSingleton<ISessionPassEngine, PackDrivenSessionPassEngine>();
        services.TryAddSingleton<IOhmLibraryOperations, OhmLibraryOperations>();

        if (cpuPacks is not null)
        {
            services.Replace(ServiceDescriptor.Singleton<ICpuPackRegistry>(new CpuPackRegistry(cpuPacks)));
        }
        else
        {
            services.TryAddSingleton<ICpuPackRegistry>(new CpuPackRegistry(Array.Empty<ResolvedCpuPack>()));
        }

        return services;
    }
}
