using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>The valid suite through the pack verifier: every checked-in acceptance case assembles to its exact bytes with no diagnostics.</summary>
public sealed class CorpusValidTests
{
    [Fact]
    public void ValidSuite_PassesThroughPackVerifier()
    {
        var cases = CorpusSuites.LoadSuite("valid");
        var pack = CorpusSuites.ResolveWithKit("corpus-valid", CorpusSuites.ToKit(cases));

        var report = PackFixtures.Verifier().Verify(pack, CorpusCaseAssembler.Wired());

        Assert.True(report.FailedCount == 0, Describe(report));
        Assert.Equal(cases.Count, report.PassedCount);
        Assert.Equal(0, report.UndeterminedCount);
        Assert.True(report.IsAccepted);
    }

    internal static string Describe(PackVerificationReport report)
    {
        var lines = new List<string>();
        foreach (var result in report.Results)
        {
            if (result.Outcome != CaseVerificationOutcome.Passed)
            {
                lines.Add(string.Concat(result.CaseId, ": ", result.Outcome.ToString(), " ", result.Detail));
            }
        }

        return string.Join("\n", lines);
    }
}
