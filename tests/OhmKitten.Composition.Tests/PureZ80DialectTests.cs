using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class PureZ80DialectTests
{
    private static ResolvedCpuPack LoadShippedZ80Pack()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? packPath = null;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(candidate))
            {
                packPath = candidate;
                break;
            }

            dir = dir.Parent;
        }

        Assert.NotNull(packPath);

        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        using var provider = services.BuildServiceProvider();

        var reader = provider.GetRequiredService<ICpuPackJsonReader>();
        var loader = provider.GetRequiredService<ICpuPackLoader>();

        var resolved = loader.Resolve(reader.Read(File.ReadAllText(packPath!)), Array.Empty<CpuPack>());
        Assert.True(resolved.Success, string.Join("; ", resolved.Diagnostics.Select(d => d.Message)));
        return resolved.Resolved!;
    }

    [Fact]
    public void PureZ80Dialect_AssemblesStandardZ80AndSetsDialectMetadata()
    {
        var pack = LoadShippedZ80Pack();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));
        var config = SessionOptionsMapper.ToSessionConfiguration(
            new AssembleOptions { Cpu = CpuId.Z80 },
            dialectId: SessionOptionsMapper.PureZ80DialectId);

        var result = assembler.Facade.Assemble("ORG 1000H\nLD A,42H\nRET\nEND\n", "pure.asm", config);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code}: {d.Message}")));
        Assert.Equal(new byte[] { 0x3E, 0x42, 0xC9 }, result.Image.ToArray());
        Assert.NotNull(result.SourceObject);
        Assert.Equal(SessionOptionsMapper.PureZ80DialectId, result.SourceObject!.Metadata.DialectId);
    }

    [Fact]
    public void PureZ80Dialect_RejectsOhmExtensionsWithoutAffectingDefaultOhmDialect()
    {
        var pack = LoadShippedZ80Pack();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));

        const string ohmSource = "ORG 0000H\nA=B\nPUSH HL,DE\n";

        var ohmResult = assembler.Assemble(ohmSource, "ohm.asm");
        Assert.True(ohmResult.Success, string.Join("; ", ohmResult.Diagnostics.Select(d => $"{d.Code}: {d.Message}")));
        Assert.Equal(new byte[] { 0x78, 0xE5, 0xD5 }, ohmResult.Image.ToArray());

        var pureConfig = SessionOptionsMapper.ToSessionConfiguration(
            new AssembleOptions { Cpu = CpuId.Z80 },
            dialectId: SessionOptionsMapper.PureZ80DialectId);
        var pureResult = assembler.Facade.Assemble(ohmSource, "pure.asm", pureConfig);

        Assert.False(pureResult.Success);
        Assert.Equal(2, pureResult.Diagnostics.Count);
        Assert.All(pureResult.Diagnostics, d => Assert.Equal("OHM-SYN-001", d.Code.Value));
    }
}
