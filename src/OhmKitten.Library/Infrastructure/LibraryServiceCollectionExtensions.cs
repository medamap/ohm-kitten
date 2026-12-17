using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OhmKitten.Library.Application;
using OhmKitten.Library.Domain;

namespace OhmKitten.Library.Infrastructure;

/// <summary>Registers the Library services and the native library format.</summary>
public static class LibraryServiceCollectionExtensions
{
    /// <summary>Adds the librarian and the native library format once.</summary>
    /// <remarks>
    /// No member codec is registered here: the host supplies an
    /// <see cref="ISourceObjectCodec"/> backed by its object format
    /// (M5 composition wiring).
    /// </remarks>
    /// <param name="services">The service collection to update.</param>
    /// <returns>The same service collection for fluent composition.</returns>
    public static IServiceCollection AddLibrary(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<ILibraryFormat, NativeLibraryFormat>();
        services.TryAddSingleton<ILibrarian, Librarian>();
        return services;
    }
}
