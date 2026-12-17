using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Registers the ObjectIO format sub-responsibilities.</summary>
public static class ObjectIOServiceCollectionExtensions
{
    /// <summary>Adds the native object format to the service collection once.</summary>
    /// <param name="services">The service collection to update.</param>
    /// <returns>The same service collection for fluent composition.</returns>
    public static IServiceCollection AddObjectIO(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<ISourceObjectFormat, NativeObjectFormat>();
        services.TryAddSingleton<IListingFormatter, ListingFormatter>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBinaryOutputFormat, RawBinaryFormat>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBinaryOutputFormat, SosObjFormat>());
        return services;
    }
}
