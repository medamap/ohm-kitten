using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class NotationOptimizationBoundaryE2ETests
{
    private static readonly Lazy<ResolvedCpuPack> ShippedZ80 = new(LoadShippedZ80Pack);

    private static ResolvedCpuPack LoadShippedZ80Pack()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(candidate))
            {
                var services = new ServiceCollection();
                services.AddCpuAbstraction();
                using var sp = services.BuildServiceProvider();
                var pack = sp.GetRequiredService<ICpuPackJsonReader>().Read(File.ReadAllText(candidate));
                var resolved = sp.GetRequiredService<ICpuPackLoader>().Resolve(pack, Array.Empty<CpuPack>());
                Assert.True(resolved.Success, string.Join("; ", resolved.Diagnostics.Select(d => d.Message)));
                return resolved.Resolved!;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate packs/z80/z80.pack.json.");
    }

    private static OhmAssembler CreateShippedZ80Assembler() =>
        OhmAssembler.Create(b => b.AddCpuPack(ShippedZ80.Value));

    [Fact]
    public void Defect1_MinimalRepro_SyntheticAssignmentZero_EmitsXorA()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ORG 0C000H
        AN: DS 1
        (AN)=0
        """;

        var result = asm.Assemble(source, "defect1_min.asm");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(new byte[] { 0x00, 0xAF, 0x32, 0x00, 0xC0 }, result.Image.ToArray());
    }

    [Fact]
    public void Defect1_HistoricalSourceMultiStatement_AndIndirectDeZero_EmitXorA_WhileNonLiteralZeroDoesNot()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ZERO EQU 0
        ORG 0C000H
        AN: DS 1
        BANK: DS 1
            (AN)=0:(BANK)=0
            (AN)=00H
            (AN)=$00
            (AN)=ZERO
            (AN)=0+0
            (DE)=0
            (DE)=00H
            (DE)=ZERO
        """;

        var result = asm.Assemble(source, "defect1_variants.asm", new AssembleOptions { AllowMultiStatement = true });
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));
        Assert.Empty(result.Diagnostics);

        var expected = new byte[]
        {
            0x00, 0x00,                         // AN: DS 1 ; BANK: DS 1
            0xAF, 0x32, 0x00, 0xC0,             // (AN)=0       -> XOR A ; LD ($C000),A
            0xAF, 0x32, 0x01, 0xC0,             // (BANK)=0     -> XOR A ; LD ($C001),A
            0x3E, 0x00, 0x32, 0x00, 0xC0,       // (AN)=00H     -> LD A,00H ; LD ($C000),A
            0x3E, 0x00, 0x32, 0x00, 0xC0,       // (AN)=$00     -> LD A,00H ; LD ($C000),A
            0x3E, 0x00, 0x32, 0x00, 0xC0,       // (AN)=ZERO    -> LD A,00H ; LD ($C000),A
            0x3E, 0x00, 0x32, 0x00, 0xC0,       // (AN)=0+0     -> LD A,00H ; LD ($C000),A
            0xAF, 0x12,                         // (DE)=0       -> XOR A ; LD (DE),A
            0x3E, 0x00, 0x12,                   // (DE)=00H     -> LD A,00H ; LD (DE),A
            0x3E, 0x00, 0x12,                   // (DE)=ZERO    -> LD A,00H ; LD (DE),A
        };
        Assert.Equal(expected, result.Image.ToArray());
    }

    [Fact]
    public void Defect2_MinimalRepro_Lowered16BitComparisonDerivedLowZero_EmitsCp00NotOrA()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        CBUFF EQU $7000
        CSIZE EQU $0800
        ORG $3000
        IF HL=CBUFF+CSIZE THEN
          DS 6
        FI
        """;

        var result = asm.Assemble(source, "defect2_min.asm");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));
        Assert.Empty(result.Diagnostics);

        var expected = new byte[]
        {
            0x7C, 0xFE, 0x78, 0x20, 0x03,       // LD A,H ; CP 78H ; JR NZ,+3
            0x7D, 0xFE, 0x00, 0x20, 0x06,       // LD A,L ; CP 00H ; JR NZ,+6
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // DS 6
        };
        Assert.Equal(expected, result.Image.ToArray());
    }

    [Fact]
    public void Defect2_SameClassPaths_DerivedHighByteAndNonLiteralZeroInConditions_FailClosed()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ZERO EQU 0
        ORG $3000
        IF HL=1 THEN
          DS 6
        FI
        IF BC=$7800 THEN
          DS 6
        FI
        IF DE=$0010 THEN
          DS 6
        FI
        IF A=ZERO THEN
          NOP
        FI
        IF B=ZERO THEN
          NOP
        FI
        IF A=0+0 THEN
          NOP
        FI
        IF A=0 THEN
          NOP
        FI
        IF B=0 THEN
          NOP
        FI
        IF HL=0 THEN
          NOP
        FI
        """;

        var result = asm.Assemble(source, "defect2_same_class.asm");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));
        Assert.Empty(result.Diagnostics);

        var expected = new byte[]
        {
            // IF HL=1 THEN DS 6 FI (derived high byte 0x00 -> CP 00H, not OR A)
            0x7C, 0xFE, 0x00, 0x20, 0x03,
            0x7D, 0xFE, 0x01, 0x20, 0x06,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // IF BC=$7800 THEN DS 6 FI (derived low byte 0x00 -> CP 00H)
            0x78, 0xFE, 0x78, 0x20, 0x03,
            0x79, 0xFE, 0x00, 0x20, 0x06,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // IF DE=$0010 THEN DS 6 FI (derived high byte 0x00 -> CP 00H)
            0x7A, 0xFE, 0x00, 0x20, 0x03,
            0x7B, 0xFE, 0x10, 0x20, 0x06,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            // IF A=ZERO THEN NOP FI (symbol -> CP 00H)
            0xFE, 0x00, 0x20, 0x01, 0x00,
            // IF B=ZERO THEN NOP FI (symbol -> LD A,B ; CP 00H)
            0x78, 0xFE, 0x00, 0x20, 0x01, 0x00,
            // IF A=0+0 THEN NOP FI (expression -> CP 00H)
            0xFE, 0x00, 0x20, 0x01, 0x00,
            // IF A=0 THEN NOP FI (source literal 0 -> OR A)
            0xB7, 0x20, 0x01, 0x00,
            // IF B=0 THEN NOP FI (source literal 0 -> INC B ; DEC B)
            0x04, 0x05, 0x20, 0x01, 0x00,
            // IF HL=0 THEN NOP FI (source literal 0 -> LD A,H ; OR L)
            0x7C, 0xB5, 0x20, 0x01, 0x00,
        };
        Assert.Equal(expected, result.Image.ToArray());
    }
}
