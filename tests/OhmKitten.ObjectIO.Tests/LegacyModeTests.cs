using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class LegacyModeTests
{
    [Fact]
    public void MissingStampDefaultsToTraditional()
    {
        var bytes = new ObjectFileBuilder { Flags = 0 }.Build();
        var services = new ServiceCollection();
        services.AddObjectIO();
        using var provider = services.BuildServiceProvider();
        var format = provider.GetRequiredService<ISourceObjectFormat>();
        Assert.Equal(AssemblyMode.Traditional, format.Read(bytes).Value.Mode);
    }
}
