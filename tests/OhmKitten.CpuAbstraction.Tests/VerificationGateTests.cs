using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class VerificationGateTests
{
    [Fact]
    public void AcceptedReportBuildsVerifiedPack()
    {
        var pack = ResolveEmpty("base");
        var report = new PackVerificationReport(
            new CpuPackId("base"),
            new[] { new CaseVerificationResult("nop", CaseVerificationOutcome.Passed, string.Empty) });

        var created = VerifiedCpuPack.Create(pack, report);

        Assert.True(created.IsSuccess);
        Assert.Same(pack, created.Value.Pack);
        Assert.Same(report, created.Value.Report);
    }

    [Fact]
    public void ForeignReportIsRefused()
    {
        var pack = ResolveEmpty("base");
        var report = new PackVerificationReport(
            new CpuPackId("other"),
            new[] { new CaseVerificationResult("nop", CaseVerificationOutcome.Passed, string.Empty) });

        var created = VerifiedCpuPack.Create(pack, report);

        Assert.True(created.IsFailure);
        Assert.Equal("PackReportMismatch", created.Error.Code);
    }

    [Fact]
    public void UnacceptedReportIsRefused()
    {
        var pack = ResolveEmpty("base");
        var failed = new PackVerificationReport(
            new CpuPackId("base"),
            new[] { new CaseVerificationResult("nop", CaseVerificationOutcome.Failed, "bytes differ") });
        var undetermined = new PackVerificationReport(
            new CpuPackId("base"),
            new[] { new CaseVerificationResult("open", CaseVerificationOutcome.Undetermined, string.Empty) });

        Assert.True(VerifiedCpuPack.Create(pack, failed).IsFailure);
        Assert.Equal("PackNotVerified", VerifiedCpuPack.Create(pack, failed).Error.Code);
        Assert.True(VerifiedCpuPack.Create(pack, undetermined).IsFailure);
    }

    [Fact]
    public void BundleHoldsVerifiedPacksOnly()
    {
        var pack = ResolveEmpty("base");
        var report = new PackVerificationReport(
            new CpuPackId("base"),
            new[] { new CaseVerificationResult("nop", CaseVerificationOutcome.Passed, string.Empty) });
        var verified = VerifiedCpuPack.Create(pack, report).Value;

        var bundle = CpuPackBundle.Create("session", new[] { verified });

        Assert.Equal("session", bundle.Name);
        Assert.True(bundle.TryFind(new CpuPackId("base"), out var found));
        Assert.Same(verified, found);
        Assert.False(bundle.TryFind(new CpuPackId("absent"), out _));
    }

    [Fact]
    public void BundleArgumentsAreValidated()
    {
        var pack = ResolveEmpty("base");
        var report = new PackVerificationReport(
            new CpuPackId("base"),
            new[] { new CaseVerificationResult("nop", CaseVerificationOutcome.Passed, string.Empty) });
        var verified = VerifiedCpuPack.Create(pack, report).Value;

        Assert.Throws<ArgumentException>(() => CpuPackBundle.Create(" ", new[] { verified }));
        Assert.Throws<ArgumentException>(() => CpuPackBundle.Create("session", new[] { verified, null! }));
    }

    private static ResolvedCpuPack ResolveEmpty(string packId)
    {
        var root = PackFixtures.RootPack(packId, "base-subset");
        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());
        Assert.True(result.Success);
        return result.Resolved!;
    }
}
