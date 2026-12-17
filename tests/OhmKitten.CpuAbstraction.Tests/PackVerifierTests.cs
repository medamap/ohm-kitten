using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class PackVerifierTests
{
    [Fact]
    public void MatchingKitPasses()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("nop", "NOP", PackBytesExpectation.Exact(new byte[] { 0x00 }), Array.Empty<string>()),
            new PackConformanceCase(
                "bad",
                "HLT ???",
                PackBytesExpectation.Exact(Array.Empty<byte>()),
                new[] { "OHM-SYN-001" }),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["NOP"] = new(new byte[] { 0x00 }, Array.Empty<string>()),
            ["HLT ???"] = new(Array.Empty<byte>(), new[] { "OHM-SYN-001" }),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(new CpuPackId("base"), report.PackId);
        Assert.Equal(2, report.PassedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.Equal(0, report.UndeterminedCount);
        Assert.True(report.IsAccepted);
    }

    [Fact]
    public void ByteMismatchFailsWithDetail()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("nop", "NOP", PackBytesExpectation.Exact(new byte[] { 0x00 }), Array.Empty<string>()),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["NOP"] = new(new byte[] { 0xFF }, Array.Empty<string>()),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(0, report.PassedCount);
        Assert.Equal(1, report.FailedCount);
        Assert.False(report.IsAccepted);
        Assert.Equal(CaseVerificationOutcome.Failed, report.Results[0].Outcome);
        Assert.Contains("0x00", report.Results[0].Detail, StringComparison.Ordinal);
        Assert.Contains("0xFF", report.Results[0].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void LengthMismatchFails()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("nop", "NOP", PackBytesExpectation.Exact(new byte[] { 0x00, 0x01 }), Array.Empty<string>()),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["NOP"] = new(new byte[] { 0x00 }, Array.Empty<string>()),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(1, report.FailedCount);
        Assert.False(report.IsAccepted);
    }

    [Fact]
    public void DiagnosticMismatchFails()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase(
                "bad",
                "HLT ???",
                PackBytesExpectation.Exact(Array.Empty<byte>()),
                new[] { "OHM-SYN-001" }),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["HLT ???"] = new(Array.Empty<byte>(), new[] { "OHM-SYN-004" }),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(1, report.FailedCount);
        Assert.False(report.IsAccepted);
        Assert.Contains("OHM-SYN-001", report.Results[0].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void UndeterminedBytesSkipComparisonButNotTheGate()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("open", "NOP", PackBytesExpectation.Undetermined(), Array.Empty<string>()),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["NOP"] = new(new byte[] { 0xDE, 0xAD }, Array.Empty<string>()),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(0, report.PassedCount);
        Assert.Equal(1, report.UndeterminedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.Equal(CaseVerificationOutcome.Undetermined, report.Results[0].Outcome);
        Assert.False(report.IsAccepted);
    }

    [Fact]
    public void UndeterminedCaseWithDiagnosticMismatchFails()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("open", "NOP", PackBytesExpectation.Undetermined(), new[] { "OHM-SYN-001" }),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["NOP"] = new(new byte[] { 0x00 }, Array.Empty<string>()),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(1, report.FailedCount);
        Assert.False(report.IsAccepted);
    }

    [Fact]
    public void EmptyKitIsNotAccepted()
    {
        var pack = ResolveWithKit(PackVerificationKit.Empty);

        var report = PackFixtures.Verifier().Verify(pack, new StubAssembler(new Dictionary<string, CaseAssemblyResult>()));

        Assert.Equal(0, report.PassedCount);
        Assert.False(report.IsAccepted);
    }

    [Fact]
    public void MixedKitCountsEachOutcome()
    {
        var kit = new PackVerificationKit(new[]
        {
            new PackConformanceCase("good", "NOP", PackBytesExpectation.Exact(new byte[] { 0x00 }), Array.Empty<string>()),
            new PackConformanceCase("open", "HLT", PackBytesExpectation.Undetermined(), Array.Empty<string>()),
            new PackConformanceCase("bad", "???", PackBytesExpectation.Exact(new byte[] { 0x00 }), Array.Empty<string>()),
        });
        var pack = ResolveWithKit(kit);
        var assembler = new StubAssembler(new Dictionary<string, CaseAssemblyResult>
        {
            ["NOP"] = new(new byte[] { 0x00 }, Array.Empty<string>()),
            ["HLT"] = new(new byte[] { 0x76 }, Array.Empty<string>()),
            ["???"] = new(new byte[] { 0xFF }, Array.Empty<string>()),
        });

        var report = PackFixtures.Verifier().Verify(pack, assembler);

        Assert.Equal(1, report.PassedCount);
        Assert.Equal(1, report.UndeterminedCount);
        Assert.Equal(1, report.FailedCount);
        Assert.False(report.IsAccepted);
        Assert.Equal("good", report.Results[0].CaseId);
        Assert.Equal("open", report.Results[1].CaseId);
        Assert.Equal("bad", report.Results[2].CaseId);
    }

    private static ResolvedCpuPack ResolveWithKit(PackVerificationKit kit)
    {
        var root = PackFixtures.RootPack("base", "base-subset", kit: kit);
        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }

    private sealed class StubAssembler : ICaseAssembler
    {
        private readonly Dictionary<string, CaseAssemblyResult> _answers;

        internal StubAssembler(Dictionary<string, CaseAssemblyResult> answers)
        {
            _answers = answers;
        }

        public CaseAssemblyResult AssembleCase(string sourceFragment) => _answers[sourceFragment];
    }
}
