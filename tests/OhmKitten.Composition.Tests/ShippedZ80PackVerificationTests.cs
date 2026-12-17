using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class ShippedZ80PackVerificationTests
{
    private static string ShippedZ80PackPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate packs/z80/z80.pack.json from test output directory.");
    }

    private static (ResolvedCpuPack Pack, IPackVerifier Verifier) LoadShippedZ80PackAndVerifier()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        var provider = services.BuildServiceProvider();

        var reader = provider.GetRequiredService<ICpuPackJsonReader>();
        var loader = provider.GetRequiredService<ICpuPackLoader>();
        var verifier = provider.GetRequiredService<IPackVerifier>();

        var pack = reader.Read(File.ReadAllText(ShippedZ80PackPath()));
        var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(resolved.Success, string.Join("; ", resolved.Diagnostics.Select(d => d.Message)));
        return (resolved.Resolved!, verifier);
    }

    [Fact]
    public void ShippedZ80Pack_PassesPackVerificationKitGate()
    {
        var (pack, verifier) = LoadShippedZ80PackAndVerifier();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));
        var caseAssembler = new OhmSessionCaseAssembler(assembler);

        var report = verifier.Verify(pack, caseAssembler);

        Assert.True(
            report.IsAccepted,
            string.Join("; ", report.Results.Where(r => r.Outcome == CaseVerificationOutcome.Failed).Select(r => $"{r.CaseId}: {r.Detail}")));
        Assert.Equal(0, report.FailedCount);
        Assert.True(report.PassedCount > 0);
        Assert.Equal(pack.VerificationKit.Cases.Count, report.PassedCount);
    }

    [Fact]
    public void RelativeBranch_JrAndDjnz_ComputeForwardBackwardAndBoundaryDisplacements()
    {
        var (pack, _) = LoadShippedZ80PackAndVerifier();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));

        var source = string.Join("\n", new[]
        {
            "ORG 1000H",
            "TOP:",
            "  JR FWD",
            "  JR NZ,FWD",
            "  JR Z,TOP",
            "  JR NC,TOP",
            "  JR C,TOP",
            "  DJNZ TOP",
            "FWD:",
            "  RET",
            "END",
        });

        var result = assembler.Assemble(source, "rel.asm");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code}: {d.Message}")));

        // 1000: JR FWD (100C) -> disp = 100C - 1002 = +10 (0A)
        // 1002: JR NZ,FWD (100C) -> disp = 100C - 1004 = +8 (08)
        // 1004: JR Z,TOP (1000) -> disp = 1000 - 1006 = -6 (FA)
        // 1006: JR NC,TOP (1000) -> disp = 1000 - 1008 = -8 (F8)
        // 1008: JR C,TOP (1000) -> disp = 1000 - 100A = -10 (F6)
        // 100A: DJNZ TOP (1000) -> disp = 1000 - 100C = -12 (F4)
        // 100C: RET (C9)
        var expected = new byte[]
        {
            0x18, 0x0A,
            0x20, 0x08,
            0x28, 0xFA,
            0x30, 0xF8,
            0x38, 0xF6,
            0x10, 0xF4,
            0xC9,
        };
        Assert.Equal(expected, result.Image.ToArray());
    }

    [Fact]
    public void RelativeBranch_ExactMaxAndMinBoundsReach_OutOfRangeFailsClosed()
    {
        var (pack, _) = LoadShippedZ80PackAndVerifier();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));

        // +127 forward: JR (2 bytes) + DS 127 + NOP -> disp = +127 (0x7F)
        var maxOk = assembler.Assemble("ORG 1000H\nJR T\nDS 127\nT: NOP\n", "max_ok.asm");
        Assert.True(maxOk.Success, string.Join("; ", maxOk.Diagnostics.Select(d => d.Message)));
        Assert.Equal(0x18, maxOk.Image.Span[0]);
        Assert.Equal(0x7F, maxOk.Image.Span[1]);

        // -128 backward: T: DS 126 + JR T (2 bytes) -> disp = 1000 - (1000 + 128) = -128 (0x80)
        var minOk = assembler.Assemble("ORG 1000H\nT: DS 126\nJR T\n", "min_ok.asm");
        Assert.True(minOk.Success, string.Join("; ", minOk.Diagnostics.Select(d => d.Message)));
        Assert.Equal(0x18, minOk.Image.Span[126]);
        Assert.Equal(0x80, minOk.Image.Span[127]);

        // +128 forward: out of range -> OHM-GEN-004
        var tooFarFwd = assembler.Assemble("ORG 1000H\nJR T\nDS 128\nT: NOP\n", "far_fwd.asm");
        Assert.False(tooFarFwd.Success);
        Assert.Contains(tooFarFwd.Diagnostics, d => d.Code.Value == "OHM-GEN-004");

        // -129 backward: out of range -> OHM-GEN-004
        var tooFarBack = assembler.Assemble("ORG 1000H\nT: DS 127\nDJNZ T\n", "far_back.asm");
        Assert.False(tooFarBack.Success);
        Assert.Contains(tooFarBack.Diagnostics, d => d.Code.Value == "OHM-GEN-004");
    }

    [Fact]
    public void ShippedZ80Pack_EndToEnd_EncodesAllNativeFamilies()
    {
        var (pack, _) = LoadShippedZ80PackAndVerifier();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));

        var source = string.Join("\n", new[]
        {
            "ORG 2000H",
            "LD A,0",               // AF (E6 opt)
            "LD A,00H",             // 3E 00
            "LD A,-1",              // 3E FF
            "LD A,(HL)",            // 7E
            "LD (IX+5),A",          // DD 77 05
            "LD B,(IY-3)",          // FD 46 FD
            "LD IXH,12H",           // DD 26 12
            "LD HL,(1234H)",        // 2A 34 12
            "LD BC,(1234H)",        // ED 4B 34 12
            "LD I,A",               // ED 47
            "LD A,R",               // ED 5F
            "ADD A,B",              // 80
            "ADC HL,DE",            // ED 5A
            "SBC HL,BC",            // ED 42
            "SUB 10H",              // D6 10
            "AND 00111111B",        // E6 3F
            "XOR 1",                // EE 01
            "OR C",                 // B1
            "CP (IX+1)",            // DD BE 01
            "INC HL/HL/DE",         // 23 23 13
            "DEC A,B",              // 3D 05
            "PUSH AF/BC/DE",        // F5 C5 D5
            "POP DE/BC/AF",         // D1 C1 F1
            "RLCA",                 // 07
            "RRA",                  // 1F
            "RLD",                  // ED 6F
            "SLA B",                // CB 20
            "SLL C",                // CB 31
            "SRL (IY+2)",           // FD CB 02 3E
            "BIT 7,H",              // CB 7C
            "RES 0,(HL)",           // CB 86
            "SET 3,(IX+4)",         // DD CB 04 DE
            "IN A,(0FEH)",          // DB FE
            "IN B,(C)",             // ED 40
            "IN A,(BC)",            // ED 78
            "OUT (C),A",            // ED 79
            "OUT (BC),C",           // ED 49
            "EX DE,HL",             // EB
            "EX HL,DE",             // EB
            "EX AF,AF'",            // 08
            "EX (SP),IX",           // DD E3
            "EXX",                  // D9
            "LDIR",                 // ED B0
            "CPDR",                 // ED B9
            "OTIR",                 // ED B3
            "DI",                   // F3
            "EI",                   // FB
            "NEG",                  // ED 44
            "IM 2",                 // ED 5E
            "RET PO",               // E0
            "RET PE",               // E8
            "RET P",                // F0
            "RET M",                // F8
            "RETI",                 // ED 4D
            "RST 38H",              // FF
            "END",
        });

        var result = assembler.Assemble(source, "all_families.asm");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} L{d.Location?.Line}: {d.Message}")));

        var expected = new byte[]
        {
            0xAF,
            0x3E, 0x00,
            0x3E, 0xFF,
            0x7E,
            0xDD, 0x77, 0x05,
            0xFD, 0x46, 0xFD,
            0xDD, 0x26, 0x12,
            0x2A, 0x34, 0x12,
            0xED, 0x4B, 0x34, 0x12,
            0xED, 0x47,
            0xED, 0x5F,
            0x80,
            0xED, 0x5A,
            0xED, 0x42,
            0xD6, 0x10,
            0xE6, 0x3F,
            0xEE, 0x01,
            0xB1,
            0xDD, 0xBE, 0x01,
            0x23, 0x23, 0x13,
            0x3D, 0x05,
            0xF5, 0xC5, 0xD5,
            0xD1, 0xC1, 0xF1,
            0x07,
            0x1F,
            0xED, 0x6F,
            0xCB, 0x20,
            0xCB, 0x31,
            0xFD, 0xCB, 0x02, 0x3E,
            0xCB, 0x7C,
            0xCB, 0x86,
            0xDD, 0xCB, 0x04, 0xDE,
            0xDB, 0xFE,
            0xED, 0x40,
            0xED, 0x78,
            0xED, 0x79,
            0xED, 0x49,
            0xEB,
            0xEB,
            0x08,
            0xDD, 0xE3,
            0xD9,
            0xED, 0xB0,
            0xED, 0xB9,
            0xED, 0xB3,
            0xF3,
            0xFB,
            0xED, 0x44,
            0xED, 0x5E,
            0xE0,
            0xE8,
            0xF0,
            0xF8,
            0xED, 0x4D,
            0xFF,
        };
        Assert.Equal(expected, result.Image.ToArray());
    }

    [Fact]
    public void IndexedDisplacementOutOfRange_FailsClosedWithOutOfRangeDiagnostic()
    {
        var (pack, _) = LoadShippedZ80PackAndVerifier();
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack));

        var pos = assembler.Assemble("ORG 0\nLD A,(IX+128)\n", "ix_pos.asm");
        Assert.False(pos.Success);
        Assert.Contains(pos.Diagnostics, d => d.Code.Value == "OHM-GEN-003");

        var neg = assembler.Assemble("ORG 0\nLD A,(IY-129)\n", "iy_neg.asm");
        Assert.False(neg.Success);
        Assert.Contains(neg.Diagnostics, d => d.Code.Value == "OHM-GEN-003");
    }

    private sealed class OhmSessionCaseAssembler : ICaseAssembler
    {
        private readonly OhmAssembler _assembler;

        public OhmSessionCaseAssembler(OhmAssembler assembler) => _assembler = assembler;

        public CaseAssemblyResult AssembleCase(string sourceFragment)
        {
            var result = _assembler.Assemble(sourceFragment, "kit_case.asm", new AssembleOptions { AllowMultiStatement = true });
            var codes = new string[result.Diagnostics.Count];
            for (var i = 0; i < result.Diagnostics.Count; i++)
            {
                codes[i] = result.Diagnostics[i].Code.Value;
            }

            return new CaseAssemblyResult(result.Image.ToArray(), codes);
        }
    }
}
