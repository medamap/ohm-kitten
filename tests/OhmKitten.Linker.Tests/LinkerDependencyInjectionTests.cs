using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Linker.Application;
using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerDependencyInjectionTests
{
    [Fact]
    public void AddLinkerRegistersLinkerOnce()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddLinker());
        services.AddLinker();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILinker));

        using var provider = services.BuildServiceProvider();
        var linker = provider.GetRequiredService<ILinker>();

        Assert.NotNull(linker);
        Assert.Same(linker, provider.GetRequiredService<ILinker>());
    }

    [Fact]
    public void AddLinkerRegistersDefaultEvaluatorOnce()
    {
        var services = new ServiceCollection();

        services.AddLinker();
        services.AddLinker();
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IFixupExpressionEvaluator));

        using var provider = services.BuildServiceProvider();
        var evaluator = provider.GetRequiredService<IFixupExpressionEvaluator>();

        Assert.IsType<SymbolNameFixupEvaluator>(evaluator);
        Assert.Same(evaluator, provider.GetRequiredService<IFixupExpressionEvaluator>());
    }

    [Fact]
    public void AddLinkerRejectsNullServices()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddLinker());
    }
}
