using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>The invalid suite through the pack verifier: every checked-in rejection case emits no bytes and exactly its expected codes.</summary>
public sealed class CorpusInvalidTests
{
    [Fact]
    public void InvalidSuite_PassesThroughPackVerifier()
    {
        var cases = CorpusSuites.LoadSuite("invalid");
        var pack = CorpusSuites.ResolveWithKit("corpus-invalid", CorpusSuites.ToKit(cases));

        var report = PackFixtures.Verifier().Verify(pack, CorpusCaseAssembler.Wired());

        Assert.True(report.FailedCount == 0, CorpusValidTests.Describe(report));
        Assert.Equal(cases.Count, report.PassedCount);
        Assert.Equal(0, report.UndeterminedCount);
        Assert.True(report.IsAccepted);
    }
}
