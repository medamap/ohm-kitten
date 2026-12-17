using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class StructuredLoweringE2ETests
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
    public void HistoricalKeyConditions_LowerToExactOriginalZ80Bytes()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ORG $C000
        IF A="7" OR A="4" OR A="1" OR BIT(2,B)=0 THEN INC A
        IF H<080H THEN
          IF HL>8191*2 THEN HL=8191*2
        ELSE
          IF HL<064 THEN HL=64
        FI
        IF (DE)="-" THEN INC C:INC DE
        [ INC A:SBC HL,DE ] UNTIL C
        """;

        var result = asm.Assemble(source, "historical_conds.asm", new AssembleOptions { AllowMultiStatement = true });
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));

        var expected = new byte[]
        {
            // IF A="7" OR A="4" OR A="1" OR BIT(2,B)=0 THEN INC A
            0xFE, 0x37, 0x28, 0x0C,
            0xFE, 0x34, 0x28, 0x08,
            0xFE, 0x31, 0x28, 0x04,
            0xCB, 0x50, 0x20, 0x01,
            0x3C,
            // IF H<080H THEN
            0x7C, 0xFE, 0x80, 0x30, 0x0D,
            //   IF HL>8191*2 THEN HL=8191*2
            0x7D, 0xD6, 0xFF, 0x7C, 0xDE, 0x3F, 0x38, 0x03, 0x21, 0xFE, 0x3F,
            // ELSE (JR +11)
            0x18, 0x0B,
            //   IF HL<064 THEN HL=64
            0x7D, 0xD6, 0x40, 0x7C, 0xDE, 0x00, 0x30, 0x03, 0x21, 0x40, 0x00,
            // IF (DE)="-" THEN INC C:INC DE
            0x1A, 0xFE, 0x2D, 0x20, 0x02, 0x0C, 0x13,
            // [ INC A:SBC HL,DE ] UNTIL C
            0x3C, 0xED, 0x52, 0x30, 0xFB,
        };
        Assert.Equal(expected, result.Image.ToArray());
    }

    [Fact]
    public void DollarJpAndDollarJr_SwitchBranchExpansionPolicy_LikeHistoricalSource()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ORG $C200
        $JP
        IF A>3 AND A<123 THEN
          IF A>64 THEN INC C
        FI
        $JR
        IF (DE)="-" THEN INC C:INC DE
        """;

        var result = asm.Assemble(source, "jp_jr.asm", new AssembleOptions { AllowMultiStatement = true });
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));

        var expected = new byte[]
        {
            // $JP: IF A>3 AND A<123 THEN (skip to $C210)
            0xFE, 0x04, 0xDA, 0x10, 0xC2,
            0xFE, 0x7B, 0xD2, 0x10, 0xC2,
            //   IF A>64 THEN INC C (skip to $C210)
            0xFE, 0x41, 0xDA, 0x10, 0xC2,
            0x0C,
            // $JR: IF (DE)="-" THEN INC C:INC DE
            0x1A, 0xFE, 0x2D, 0x20, 0x02, 0x0C, 0x13,
        };
        Assert.Equal(expected, result.Image.ToArray());
    }

    [Fact]
    public void DollarJmpDefault_FallsBackToAbsoluteForLongLoop_WhileDollarJrFailsWithGen004()
    {
        using var asm = CreateShippedZ80Assembler();
        var body = string.Join("\n", Enumerable.Repeat("NOP", 130));

        // Default ($JMP): long loop falls back to JP NZ
        var jmpSource = $"ORG $3000\nDO D,5 [\n{body}\n]\n";
        var jmpResult = asm.Assemble(jmpSource, "jmp_long.asm", new AssembleOptions());
        Assert.True(jmpResult.Success, string.Join("; ", jmpResult.Diagnostics.Select(d => d.Message)));
        var jmpBytes = jmpResult.Image.ToArray();
        // Tail: DEC D (0x15), JP NZ, $3002 (0xC2 0x02 0x30)
        Assert.Equal(new byte[] { 0x15, 0xC2, 0x02, 0x30 }, jmpBytes[^4..]);

        // $JR: long loop fails closed with OHM-GEN-004
        var jrSource = $"ORG $3000\n$JR\nDO D,5 [\n{body}\n]\n";
        var jrResult = asm.Assemble(jrSource, "jr_long.asm", new AssembleOptions());
        Assert.False(jrResult.Success);
        Assert.Contains(jrResult.Diagnostics, d => d.Code.Value == "OHM-GEN-004");
    }

    [Fact]
    public void DoLoops_CoverRegisterMemoryOmittedInitAndUndeterminedIxFailClosed()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ORG $3000
        DO B,6 [
          NOP
        ]
        DO DE,80*25 [
          NOP
        ]
        DO (4000H),25 [
          NOP
        ]
        DO HL [
          NOP
        ]
        """;

        var result = asm.Assemble(source, "do_loops.asm", new AssembleOptions());
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));

        var expected = new byte[]
        {
            // DO B,6 [ NOP ] -> LD B,6 ; NOP ; DJNZ -3
            0x06, 0x06, 0x00, 0x10, 0xFD,
            // DO DE,80*25 [ NOP ] -> LD DE,07D0h ; NOP ; DEC DE ; LD A,D ; OR E ; JR NZ,-6
            0x11, 0xD0, 0x07, 0x00, 0x1B, 0x7A, 0xB3, 0x20, 0xFA,
            // DO (4000H),25 [ NOP ] -> LD A,25 ; LD (4000H),A ; NOP ; LD A,(4000H) ; DEC A ; LD (4000H),A ; JR NZ,-10
            0x3E, 0x19, 0x32, 0x00, 0x40, 0x00, 0x3A, 0x00, 0x40, 0x3D, 0x32, 0x00, 0x40, 0x20, 0xF6,
            // DO HL [ NOP ] (omitted init) -> NOP ; DEC HL ; LD A,H ; OR L ; JR NZ,-6
            0x00, 0x2B, 0x7C, 0xB5, 0x20, 0xFA,
        };
        Assert.Equal(expected, result.Image.ToArray());

        // DO IX [ NOP ] -> undetermined zero-check fails closed
        var ixResult = asm.Assemble("ORG $3000\nDO IX [\nNOP\n]\n", "do_ix.asm", new AssembleOptions());
        Assert.False(ixResult.Success);
        Assert.Contains(ixResult.Diagnostics, d => d.Code.Value == PackDiagnosticCodes.SchemaViolation);
    }

    [Fact]
    public void Exit_JumpsOutOfInnermostLoop_AndReportsStr004OutsideLoop()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ORG $3000
        [
          IF C THEN EXIT
          NOP
        ]
        RET
        """;

        var result = asm.Assemble(source, "exit_ok.asm", new AssembleOptions());
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        // JR NC,+2 ; JR +3 ; NOP ; JR -7 ; RET
        var expected = new byte[] { 0x30, 0x02, 0x18, 0x03, 0x00, 0x18, 0xF9, 0xC9 };
        Assert.Equal(expected, result.Image.ToArray());

        // Hidden labels must not leak into user symbol table
        Assert.DoesNotContain(result.Symbols, s => s.Name.StartsWith("..__S", StringComparison.Ordinal));

        // EXIT outside loop -> OHM-STR-004
        var bad = asm.Assemble("ORG $3000\nEXIT\n", "exit_bad.asm", new AssembleOptions());
        Assert.False(bad.Success);
        Assert.Contains(bad.Diagnostics, d => d.Code.Value == "OHM-STR-004");
    }

    [Fact]
    public void ConditionEvaluation_PropagatesYSwitchPrecedence()
    {
        using var asm = CreateShippedZ80Assembler();
        const string source = """
        ORG $3000
        IF A=1+2*3 THEN NOP
        """;

        // Y-OFF (left-to-right): (1+2)*3 = 9
        var offResult = asm.Assemble(source, "y_off.asm", new AssembleOptions { MultiplicativePrecedence = false });
        Assert.True(offResult.Success, string.Join("; ", offResult.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0xFE, 0x09, 0x20, 0x01, 0x00 }, offResult.Image.ToArray());

        // Y-ON (multiplicative precedence): 1+(2*3) = 7
        var onResult = asm.Assemble(source, "y_on.asm", new AssembleOptions { MultiplicativePrecedence = true });
        Assert.True(onResult.Success, string.Join("; ", onResult.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0xFE, 0x07, 0x20, 0x01, 0x00 }, onResult.Image.ToArray());
    }
}
