using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Library.Domain;
using OhmKitten.Library.Infrastructure;
using Xunit;

namespace OhmKitten.Library.Tests;

public sealed class LibraryDependencyInjectionTests
{
    [Fact]
    public void AddLibraryRegistersLibrarianOnce()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISourceObjectCodec, FakeSourceObjectCodec>();

        Assert.Same(services, services.AddLibrary());
        services.AddLibrary();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILibrarian));

        using var provider = services.BuildServiceProvider();
        var librarian = provider.GetRequiredService<ILibrarian>();

        Assert.NotNull(librarian);
        Assert.Same(librarian, provider.GetRequiredService<ILibrarian>());
    }

    [Fact]
    public void AddLibraryRegistersFormatOnce()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISourceObjectCodec, FakeSourceObjectCodec>();

        services.AddLibrary();
        services.AddLibrary();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILibraryFormat));

        using var provider = services.BuildServiceProvider();
        var format = provider.GetRequiredService<ILibraryFormat>();

        Assert.NotNull(format);
        Assert.Same(format, provider.GetRequiredService<ILibraryFormat>());
    }

    [Fact]
    public void AddLibraryRegistersNoMemberCodec()
    {
        var services = new ServiceCollection();

        services.AddLibrary();

        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(ISourceObjectCodec));
    }

    [Fact]
    public void AddLibraryRejectsNullServices()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddLibrary());
    }
}
