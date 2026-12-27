using System.Text.Json.Nodes;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class Mos6502SpikeTests
{
    private static string ReadPack()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "packs", "6502", "6502.pack.json");
            if (File.Exists(path)) return File.ReadAllText(path);
        }

        throw new FileNotFoundException("Could not locate packs/6502/6502.pack.json");
    }

    [Theory]
    [InlineData("LDAI $42", "A942")]
    [InlineData("LDAZ $42", "A542")]
    [InlineData("LDAZ $42,X", "B542")]
    [InlineData("LDAA $1234", "AD3412")]
    [InlineData("LDAA $1234,X", "BD3412")]
    [InlineData("LDAA $42", "AD4200")]
    [InlineData("NOP", "EA")]
    [InlineData("LDAI $80\n LDAZ $FF\n LDAZ $42,X\n LDAA $0042\n LDAA $1234,X\n NOP", "A980A5FFB542AD4200BD3412EA")]
    public void EncodesThroughFacade(string source, string hex)
    {
        using var assembler = CpuPackAssemblerFactory.Create(ReadPack());
        var result = assembler.Assemble(" ORG $8000\n " + source, entrySource: "main.asm",
            options: new AssembleOptions { Cpu = new CpuId("6502") });

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(Convert.FromHexString(hex), result.Image.ToArray());
    }

    [Fact]
    public void LoaderRejectsTheFivePatternsUnderOneMnemonic()
    {
        var pack = JsonNode.Parse(ReadPack())!;
        foreach (var instruction in pack["instructions"]!.AsArray())
        {
            if (instruction!["mnemonic"]!.GetValue<string>().StartsWith("LDA", StringComparison.Ordinal))
            {
                instruction["mnemonic"] = "LDA";
            }
        }

        var error = Assert.Throws<InvalidOperationException>(() => CpuPackAssemblerFactory.Create(pack.ToJsonString()));
        Assert.Contains("Instruction 'LDA' has indistinguishable duplicate operand patterns", error.Message);
        Assert.Contains("pattern 0 and pattern 1", error.Message);
        Assert.Contains("pattern 0 and pattern 3", error.Message);
        Assert.Contains("pattern 2 and pattern 4", error.Message);
    }

    [Fact]
    public void HashPrefixIsUnresolvedEvenWithImmediateModeSelected()
    {
        using var assembler = CpuPackAssemblerFactory.Create(ReadPack());
        var result = assembler.Assemble(" ORG $8000\n LDAI #$42", entrySource: "main.asm",
            options: new AssembleOptions { Cpu = new CpuId("6502") });

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("Undef label: '#$42'"));
    }
}
