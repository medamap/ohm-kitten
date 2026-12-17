using Microsoft.Extensions.DependencyInjection;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class ObjectIODependencyInjectionTests
{
    [Fact]
    public void AddObjectIORegistersResolvableFormatOnce()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddObjectIO());
        services.AddObjectIO();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ISourceObjectFormat));

        using var provider = services.BuildServiceProvider();
        var format = provider.GetRequiredService<ISourceObjectFormat>();

        Assert.NotNull(format);
        Assert.Same(format, provider.GetRequiredService<ISourceObjectFormat>());
    }

    [Fact]
    public void AddObjectIORejectsNullServices()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddObjectIO());
    }

    [Fact]
    public void AddObjectIORegistersListingFormatterOnce()
    {
        var services = new ServiceCollection();

        services.AddObjectIO();
        services.AddObjectIO();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IListingFormatter));

        using var provider = services.BuildServiceProvider();
        var formatter = provider.GetRequiredService<IListingFormatter>();

        Assert.NotNull(formatter);
        Assert.Same(formatter, provider.GetRequiredService<IListingFormatter>());
    }

    [Fact]
    public void AddObjectIORegistersBothBinaryOutputFormatsOnce()
    {
        var services = new ServiceCollection();

        services.AddObjectIO();
        services.AddObjectIO();

        using var provider = services.BuildServiceProvider();
        var formats = provider.GetRequiredService<IEnumerable<IBinaryOutputFormat>>().ToArray();

        Assert.Equal(2, formats.Length);
        Assert.Equal(
            new[] { "raw", "sos-obj" },
            formats.Select(format => format.FormatId).OrderBy(id => id, StringComparer.Ordinal).ToArray());
    }
}
