using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>Immutable per-session configuration supplied to <see cref="IAssemblySession"/>.</summary>
public sealed class AssemblySessionConfiguration
{
    public AssemblyMode Mode { get; init; }

    public bool StrictNamespaces { get; init; }

    public const string DefaultCredits = "原作者：大貫信昭（OHM-Z80）、監督：ぽっぽ、マネージャー：藤堂胡桃、実装担当：雪代 晶、ピック";
    public const string DefaultDialectId = "ohm-z80";
    public const int DefaultSourceEncodingCodePage = 65001; // UTF-8 (Q4)
    public const int DefaultStringLiteralEncodingCodePage = 932; // Shift-JIS (Q4)

    public AssemblySessionConfiguration(
        string cpuId,
        SessionSwitchSet? switches = null,
        string dialectId = DefaultDialectId,
        string credits = DefaultCredits,
        int sourceEncodingCodePage = DefaultSourceEncodingCodePage,
        int stringLiteralEncodingCodePage = DefaultStringLiteralEncodingCodePage,
        InteractiveNoResponseMode noResponseMode = InteractiveNoResponseMode.UseDefaultAnswer,
        SessionBranchPolicy initialBranchPolicy = SessionBranchPolicy.Auto)
    {
        if (string.IsNullOrWhiteSpace(cpuId))
        {
            throw new ArgumentException("A CPU identifier is required.", nameof(cpuId));
        }

        if (string.IsNullOrWhiteSpace(dialectId))
        {
            throw new ArgumentException("A dialect identifier is required.", nameof(dialectId));
        }

        if (string.IsNullOrWhiteSpace(credits))
        {
            throw new ArgumentException("Credits text is required.", nameof(credits));
        }

        if (sourceEncodingCodePage <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceEncodingCodePage), "A positive encoding code page is required.");
        }

        if (stringLiteralEncodingCodePage <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stringLiteralEncodingCodePage), "A positive encoding code page is required.");
        }

        if (!Enum.IsDefined(typeof(InteractiveNoResponseMode), noResponseMode))
        {
            throw new ArgumentOutOfRangeException(nameof(noResponseMode), noResponseMode, "Unknown interactive no-response mode.");
        }

        if (!Enum.IsDefined(typeof(SessionBranchPolicy), initialBranchPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(initialBranchPolicy), initialBranchPolicy, "Unknown branch policy.");
        }

        CpuId = cpuId;
        DialectId = dialectId;
        Credits = credits;
        Switches = switches ?? SessionSwitchSet.Default;
        SourceEncodingCodePage = sourceEncodingCodePage;
        StringLiteralEncodingCodePage = stringLiteralEncodingCodePage;
        NoResponseMode = noResponseMode;
        InitialBranchPolicy = initialBranchPolicy;
    }

    public string CpuId { get; }

    public string DialectId { get; }

    public string Credits { get; }

    public SessionSwitchSet Switches { get; }

    public int SourceEncodingCodePage { get; }

    public int StringLiteralEncodingCodePage { get; }

    public InteractiveNoResponseMode NoResponseMode { get; }

    public SessionBranchPolicy InitialBranchPolicy { get; }
}
