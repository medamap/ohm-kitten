using System.Globalization;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>Runs verification kits case by case in kit order. Stateless and thread-safe.</summary>
internal sealed class PackVerifier : IPackVerifier
{
    public PackVerificationReport Verify(ResolvedCpuPack pack, ICaseAssembler assembler)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(assembler);

        var kit = pack.VerificationKit;
        var outcomes = new CaseVerificationResult[kit.Cases.Count];
        for (var index = 0; index < kit.Cases.Count; index++)
        {
            outcomes[index] = VerifyCase(kit.Cases[index], assembler);
        }

        return new PackVerificationReport(pack.PackId, outcomes);
    }

    private static CaseVerificationResult VerifyCase(PackConformanceCase @case, ICaseAssembler assembler)
    {
        var actual = assembler.AssembleCase(@case.SourceFragment);

        if (!DiagnosticsMatch(@case.ExpectedDiagnosticCodes, actual.DiagnosticCodes))
        {
            return new CaseVerificationResult(
                @case.CaseId,
                CaseVerificationOutcome.Failed,
                string.Concat(
                    "Diagnostics differ: expected [",
                    Join(@case.ExpectedDiagnosticCodes),
                    "] but emitted [",
                    Join(actual.DiagnosticCodes),
                    "]."));
        }

        if (@case.ExpectedBytes.IsUndetermined)
        {
            return new CaseVerificationResult(@case.CaseId, CaseVerificationOutcome.Undetermined, string.Empty);
        }

        if (!BytesMatch(@case.ExpectedBytes.Bytes, actual.Bytes, out var detail))
        {
            return new CaseVerificationResult(@case.CaseId, CaseVerificationOutcome.Failed, detail);
        }

        return new CaseVerificationResult(@case.CaseId, CaseVerificationOutcome.Passed, string.Empty);
    }

    private static bool DiagnosticsMatch(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        if (expected.Count != actual.Count)
        {
            return false;
        }

        for (var index = 0; index < expected.Count; index++)
        {
            if (!string.Equals(expected[index], actual[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool BytesMatch(IReadOnlyList<byte> expected, IReadOnlyList<byte> actual, out string detail)
    {
        if (expected.Count != actual.Count)
        {
            detail = string.Concat(
                "Byte length differs: expected ",
                expected.Count.ToString(CultureInfo.InvariantCulture),
                " but emitted ",
                actual.Count.ToString(CultureInfo.InvariantCulture),
                ".");
            return false;
        }

        for (var index = 0; index < expected.Count; index++)
        {
            if (expected[index] != actual[index])
            {
                detail = string.Concat(
                    "Byte ",
                    index.ToString(CultureInfo.InvariantCulture),
                    " differs: expected 0x",
                    expected[index].ToString("X2", CultureInfo.InvariantCulture),
                    " but emitted 0x",
                    actual[index].ToString("X2", CultureInfo.InvariantCulture),
                    ".");
                return false;
            }
        }

        detail = string.Empty;
        return true;
    }

    private static string Join(IReadOnlyList<string> codes)
    {
        if (codes.Count == 0)
        {
            return string.Empty;
        }

        var joined = codes[0] ?? string.Empty;
        for (var index = 1; index < codes.Count; index++)
        {
            joined = string.Concat(joined, ", ", codes[index]);
        }

        return joined;
    }
}
