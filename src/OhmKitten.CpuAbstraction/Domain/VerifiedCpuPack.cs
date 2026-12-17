using OhmKitten.Common.Domain;

namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>A resolved pack paired with its accepted verification report: the bundling gate (addendum §4). Constructible only through <see cref="Create"/>, which refuses packs whose report is missing, foreign, or unaccepted, so unverified packs cannot be bundled.</summary>
public sealed class VerifiedCpuPack
{
    private VerifiedCpuPack(ResolvedCpuPack pack, PackVerificationReport report)
    {
        Pack = pack;
        Report = report;
    }

    public ResolvedCpuPack Pack { get; }

    public PackVerificationReport Report { get; }

    public static Result<VerifiedCpuPack> Create(ResolvedCpuPack pack, PackVerificationReport report)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(report);

        if (!pack.PackId.Equals(report.PackId))
        {
            return Result<VerifiedCpuPack>.Failure(new Error(
                "PackReportMismatch",
                "The verification report belongs to another pack."));
        }

        if (!report.IsAccepted)
        {
            return Result<VerifiedCpuPack>.Failure(new Error(
                "PackNotVerified",
                "The pack did not pass verification and cannot be bundled."));
        }

        return Result<VerifiedCpuPack>.Success(new VerifiedCpuPack(pack, report));
    }
}
