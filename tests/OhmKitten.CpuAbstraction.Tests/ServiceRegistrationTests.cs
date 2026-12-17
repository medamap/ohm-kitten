using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class ServiceRegistrationTests
{
    [Fact]
    public void AddCpuAbstractionRegistersLoaderAndVerifierOnce()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        services.AddCpuAbstraction();

        var provider = services.BuildServiceProvider();
        var loader = provider.GetRequiredService<ICpuPackLoader>();
        var verifier = provider.GetRequiredService<IPackVerifier>();
        var parser = provider.GetRequiredService<IPackStatementParser>();
        var encoder = provider.GetRequiredService<IPackEncoder>();
        var lowering = provider.GetRequiredService<IPackConditionLowering>();

        Assert.Same(loader, provider.GetRequiredService<ICpuPackLoader>());
        Assert.Same(verifier, provider.GetRequiredService<IPackVerifier>());
        Assert.Same(parser, provider.GetRequiredService<IPackStatementParser>());
        Assert.Same(encoder, provider.GetRequiredService<IPackEncoder>());
        Assert.Same(lowering, provider.GetRequiredService<IPackConditionLowering>());
        Assert.Throws<ArgumentNullException>(() => CpuAbstractionServiceCollectionExtensions.AddCpuAbstraction(null!));
    }
}
