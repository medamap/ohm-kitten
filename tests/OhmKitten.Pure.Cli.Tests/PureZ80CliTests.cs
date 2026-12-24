using OhmKitten.Pure.Cli;
using Xunit;

namespace OhmKitten.Pure.Cli.Tests;

public sealed class PureZ80CliTests : IDisposable
{
    private readonly string _tempDir;

    public PureZ80CliTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"ohm-pure-z80-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void NamespaceOptionsPlaceAndPatchQualifiedWords()
    {
        var source = WriteSource("ns.asm", " NAMESPACE DATA\nitem: DW DATA::item");
        var output = Path.Combine(_tempDir, "ns.bin");
        var (exit, _, errors) = RunCli(source, "-o", output, "--strict-namespaces",
            "--alignment", "DATA=16", "--org", "DATA=0x1001");
        Assert.True(exit == PureZ80CliApp.ExitSuccess, errors);
        Assert.Equal(new byte[] { 0x10, 0x10 }, File.ReadAllBytes(output));
    }

    [Theory]
    [InlineData("CODE::finish - DATA::start")]
    [InlineData("CODE::finish + DATA::start")]
    [InlineData("10 - CODE::finish")]
    [InlineData("CODE::finish - DATA::start + 1")]
    public void InvalidNamespaceEquFailsBeforeWritingOutput(string expression)
    {
        var source = WriteSource("difference.asm", $"""
                NAMESPACE DATA
            start: DB 7
                NAMESPACE CODE
            finish: NOP
            span EQU {expression}
                DW span
            """);
        var output = Path.Combine(_tempDir, "difference.bin");

        var (exit, _, errors) = RunCli(source, "-o", output,
            "--org", "DATA=0x8000", "--org", "CODE=0x8100");

        Assert.Equal(PureZ80CliApp.ExitAssemblyError, exit);
        Assert.Contains("A namespace EQU must resolve to one relocatable label plus an absolute value.", errors);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void StandardZ80Sample_AssemblesToExactExpectedBytes()
    {
        // Standard Zilog Z80 sample with immediates, register transfers,
        // arithmetic, relative/absolute branches, subroutine call, and pseudo-ops.
        var asmPath = WriteSource("sample.asm", string.Join("\n", new[]
        {
            "; CSCP smoke test sample (pure Z80)",
            "COUNT EQU 3",
            "      ORG 0100H",
            "START:",
            "      LD HL,DATA",
            "      LD B,COUNT",
            "      XOR A",
            "LOOP:",
            "      ADD A,(HL)",
            "      INC HL",
            "      DJNZ LOOP",
            "      CALL STORE",
            "      JP DONE",
            "STORE:",
            "      LD (RESULT),A",
            "      RET",
            "DONE:",
            "      HALT",
            "DATA:",
            "      DB 10H,20H,30H",
            "RESULT:",
            "      DB 00H",
            "      END",
        }));

        var outPath = Path.Combine(_tempDir, "sample.bin");
        var listPath = Path.Combine(_tempDir, "sample.lst");

        var (exitCode, stdout, stderr) = RunCli(asmPath, "-o", outPath, "-l", listPath);

        Assert.Equal(PureZ80CliApp.ExitSuccess, exitCode);
        Assert.Equal(string.Empty, stdout);
        Assert.Equal(string.Empty, stderr);
        Assert.True(File.Exists(outPath));
        Assert.True(File.Exists(listPath));

        // Address map from 0100H:
        // 0100: LD HL,DATA (0113H)  -> 21 13 01
        // 0103: LD B,3              -> 06 03
        // 0105: XOR A               -> AF
        // 0106: ADD A,(HL)          -> 86
        // 0107: INC HL              -> 23
        // 0108: DJNZ LOOP (0106H)   -> 10 FC (0106 - 010A = -4 = 0xFC)
        // 010A: CALL STORE (0110H)  -> CD 10 01
        // 010D: JP DONE (0114H)     -> C3 14 01  (wait: STORE is 0110: 32 18 01, 0113: C9, DONE is 0114: 76, DATA is 0115)
        // Let's verify exact addresses:
        // 0100 (3): LD HL,0115H     -> 21 15 01
        // 0103 (2): LD B,03H        -> 06 03
        // 0105 (1): XOR A           -> AF
        // 0106 (1): ADD A,(HL)      -> 86
        // 0107 (1): INC HL          -> 23
        // 0108 (2): DJNZ 0106H      -> 10 FC
        // 010A (3): CALL 0110H      -> CD 10 01
        // 010D (3): JP 0114H        -> C3 14 01
        // 0110 (3): LD (0118H),A    -> 32 18 01
        // 0113 (1): RET             -> C9
        // 0114 (1): HALT            -> 76
        // 0115 (3): DB 10H,20H,30H  -> 10 20 30
        // 0118 (1): DB 00H          -> 00
        var expected = new byte[]
        {
            0x21, 0x15, 0x01,
            0x06, 0x03,
            0xAF,
            0x86,
            0x23,
            0x10, 0xFC,
            0xCD, 0x10, 0x01,
            0xC3, 0x14, 0x01,
            0x32, 0x18, 0x01,
            0xC9,
            0x76,
            0x10, 0x20, 0x30,
            0x00,
        };

        Assert.Equal(expected, File.ReadAllBytes(outPath));
        Assert.Contains("START:", File.ReadAllText(listPath));
    }

    [Fact]
    public void LowercaseOption_AllowsLowercaseZ80Mnemonics()
    {
        var asmPath = WriteSource("lower.asm", "ORG 0000H\nld a,55h\nret\nEND\n");
        var outPath = Path.Combine(_tempDir, "lower.bin");

        var (exitWithoutK, _, stderrWithoutK) = RunCli(asmPath, "-o", outPath);
        Assert.Equal(PureZ80CliApp.ExitAssemblyError, exitWithoutK);
        Assert.Contains("OHM-SYN-001", stderrWithoutK);
        Assert.False(File.Exists(outPath));

        var (exitWithK, _, stderrWithK) = RunCli(asmPath, "-k", "-o", outPath);
        Assert.Equal(PureZ80CliApp.ExitSuccess, exitWithK);
        Assert.Equal(string.Empty, stderrWithK);
        Assert.Equal(new byte[] { 0x3E, 0x55, 0xC9 }, File.ReadAllBytes(outPath));
    }

    [Fact]
    public void DefaultOutputPath_UsesBinExtensionNextToInput()
    {
        var asmPath = WriteSource("auto.asm", "ORG 0000H\nNOP\nHALT\n");
        var expectedBin = Path.ChangeExtension(asmPath, ".bin");

        var (exitCode, _, stderr) = RunCli(asmPath);

        Assert.Equal(PureZ80CliApp.ExitSuccess, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.True(File.Exists(expectedBin));
        Assert.Equal(new byte[] { 0x00, 0x76 }, File.ReadAllBytes(expectedBin));
    }

    [Fact]
    public void PositionalOutputPath_WritesBinaryToSecondArgument()
    {
        var asmPath = WriteSource("pos.asm", "ORG 0000H\nNOP\n");
        var outPath = Path.Combine(_tempDir, "sub", "out.rom");

        var (exitCode, _, stderr) = RunCli(asmPath, outPath);

        Assert.Equal(PureZ80CliApp.ExitSuccess, exitCode);
        Assert.Equal(string.Empty, stderr);
        Assert.Equal(new byte[] { 0x00 }, File.ReadAllBytes(outPath));
    }

    [Theory]
    [InlineData("assignment-reg", "ORG 0000H\nA=B\n", "OHM-SYN-001")]
    [InlineData("assignment-imm", "ORG 0000H\nHL=1234H\n", "OHM-SYN-001")]
    [InlineData("assignment-spaced", "ORG 0000H\nA = B\n", "OHM-SYN-001")]
    [InlineData("structured-if", "ORG 0000H\nIF A=0 THEN\nNOP\nFI\n", "OHM-SYN-001")]
    [InlineData("structured-while", "ORG 0000H\nWHILE A\n{\nDEC A\n}\n", "OHM-SYN-001")]
    [InlineData("structured-do-until", "ORG 0000H\nDO\nNOP\nUNTIL Z\n", "OHM-SYN-001")]
    [InlineData("structured-brackets", "ORG 0000H\n[\nNOP\n]\n", "OHM-SYN-001")]
    [InlineData("dollar-sw", "ORG 0000H\n$SW M\nNOP\n", "OHM-SYN-001")]
    [InlineData("dollar-include", "ORG 0000H\n$INCLUDE \"other.asm\"\nNOP\n", "OHM-SYN-001")]
    [InlineData("dollar-if", "ORG 0000H\n$IF 1\nNOP\n$ENDIF\n", "OHM-SYN-001")]
    [InlineData("dollar-begin-end", "ORG 0000H\n$BEGIN MOD1\nNOP\n$END\n", "OHM-SYN-001")]
    [InlineData("dollar-list", "ORG 0000H\n$LIST OFF\nNOP\n", "OHM-SYN-001")]
    [InlineData("headless-call", "ORG 0000H\nSUBR\nSUBR:\nRET\n", "OHM-SYN-001")]
    [InlineData("call-ret-collapse", "ORG 0000H\nCALL SUBR RET\nSUBR:\nRET\n", "OHM-SYN-004")]
    [InlineData("multi-operand-push", "ORG 0000H\nPUSH HL,DE\n", "OHM-SYN-001")]
    [InlineData("multi-operand-inc", "ORG 0000H\nINC A,B\n", "OHM-SYN-001")]
    [InlineData("chained-3op-ld", "ORG 0000H\nLD HL,DE,BC\n", "OHM-SYN-001")]
    public void OhmExtensions_FailClosedWithDiagnosticsAndNoOutputBinary(string caseName, string source, string expectedCode)
    {
        var asmPath = WriteSource($"{caseName}.asm", source);
        var outPath = Path.Combine(_tempDir, $"{caseName}.bin");

        var (exitCode, stdout, stderr) = RunCli(asmPath, "-o", outPath);

        Assert.Equal(PureZ80CliApp.ExitAssemblyError, exitCode);
        Assert.Equal(string.Empty, stdout);
        Assert.Contains(expectedCode, stderr);
        Assert.False(File.Exists(outPath), $"Expected no output binary for rejected OHM extension '{caseName}'.");
    }

    [Fact]
    public void HelpAndVersion_ReturnZeroAndPrintExpectedInfo()
    {
        var (helpCode, helpOut, helpErr) = RunCli("--help");
        Assert.Equal(PureZ80CliApp.ExitSuccess, helpCode);
        Assert.Contains("Usage:", helpOut);
        Assert.Contains("Exit codes:", helpOut);
        Assert.Equal(string.Empty, helpErr);

        var (shortHelpCode, shortHelpOut, shortHelpErr) = RunCli("-h");
        Assert.Equal(PureZ80CliApp.ExitSuccess, shortHelpCode);
        Assert.Contains("Usage:", shortHelpOut);
        Assert.Equal(string.Empty, shortHelpErr);

        var (verCode, verOut, verErr) = RunCli("--version");
        Assert.Equal(PureZ80CliApp.ExitSuccess, verCode);
        Assert.Contains(PureZ80CliApp.Version, verOut);
        Assert.Contains("原作者：大貫信昭（OHM-Z80）", verOut);
        Assert.Equal(string.Empty, verErr);
    }

    [Fact]
    public void UsageAndMissingFileErrors_ReturnExitCode2()
    {
        var (noArgsCode, _, noArgsErr) = RunCli();
        Assert.Equal(PureZ80CliApp.ExitUsageOrIoError, noArgsCode);
        Assert.Contains("input source file is required", noArgsErr);

        var (unknownOptCode, _, unknownOptErr) = RunCli("--no-such-flag");
        Assert.Equal(PureZ80CliApp.ExitUsageOrIoError, unknownOptCode);
        Assert.Contains("unknown option", unknownOptErr);

        var missingPath = Path.Combine(_tempDir, "does-not-exist.asm");
        var (missingCode, _, missingErr) = RunCli(missingPath);
        Assert.Equal(PureZ80CliApp.ExitUsageOrIoError, missingCode);
        Assert.Contains("input file not found", missingErr);
    }

    private string WriteSource(string name, string content)
    {
        var path = Path.Combine(_tempDir, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static (int ExitCode, string Stdout, string Stderr) RunCli(params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var exitCode = PureZ80CliApp.Run(args, stdout, stderr);
        return (exitCode, stdout.ToString(), stderr.ToString());
    }
}
