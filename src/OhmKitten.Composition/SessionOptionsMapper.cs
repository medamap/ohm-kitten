using OhmKitten.AssemblerCore.Application;
using OhmKitten.Linker.Domain;
using OhmKitten.Options.Domain;

namespace OhmKitten.Composition;

/// <summary>
/// Maps Options value objects into Core session configuration and Linker requests
/// without introducing cross-responsibility references (design §2.2, OHM-0027 handoff).
/// </summary>
public static class SessionOptionsMapper
{
    /// <summary>
    /// Dialect identifier for pure standard Z80 syntax without OHM-specific
    /// syntax extensions (assignment form, structured control flow, $-commands,
    /// headless calls, multi-operand shorthands, and chained three-operand LD).
    /// </summary>
    public const string PureZ80DialectId = "pure-z80";

    public static AssemblySessionConfiguration ToSessionConfiguration(
        AssembleOptions options,
        string dialectId = AssemblySessionConfiguration.DefaultDialectId,
        string credits = AssemblySessionConfiguration.DefaultCredits,
        SessionBranchPolicy initialBranchPolicy = SessionBranchPolicy.Auto)
    {
        ArgumentNullException.ThrowIfNull(options);

        var overrides = new Dictionary<SessionSwitchId, bool?>(SessionSwitchSet.SwitchCount)
        {
            [SessionSwitchId.ListAddressesWithoutObject] = options.ListAddressesWithoutObject,
            [SessionSwitchId.StopBatchOnError] = options.StopBatchOnError,
            [SessionSwitchId.ColonAsDataSeparator] = options.ColonAsDataSeparator,
            [SessionSwitchId.AllowLowerCaseMnemonics] = options.AllowLowerCaseMnemonics,
            [SessionSwitchId.CheckUndefinedInLabelDefinitions] = options.CheckUndefinedInLabelDefinitions,
            [SessionSwitchId.AllowMultiStatement] = options.AllowMultiStatement,
            [SessionSwitchId.SaveObjectPerFileInSplitAssembly] = options.SaveObjectPerFileInSplitAssembly,
            [SessionSwitchId.ExpandTabsInListing] = options.ExpandTabsInListing,
            [SessionSwitchId.MultiplicativePrecedence] = options.MultiplicativePrecedence,
            [SessionSwitchId.ListInPass1] = options.ListInPass1,
            [SessionSwitchId.ConfirmBeforeSave] = options.ConfirmBeforeSave,
            [SessionSwitchId.AllowPercentLeadingSymbols] = options.AllowPercentLeadingSymbols
        };

        var noResponseMode = options.NoResponsePolicy switch
        {
            InteractiveNoResponsePolicy.ThrowException => InteractiveNoResponseMode.ThrowException,
            InteractiveNoResponsePolicy.UseDefaultResponse => InteractiveNoResponseMode.UseDefaultAnswer,
            null => InteractiveNoResponseMode.UseDefaultAnswer,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.NoResponsePolicy, "Unknown interactive no-response policy.")
        };

        return new AssemblySessionConfiguration(
            cpuId: options.Cpu.Value,
            switches: SessionSwitchSet.FromApiOverrides(overrides),
            dialectId: dialectId,
            credits: credits,
            sourceEncodingCodePage: options.SourceTextEncoding.CodePage,
            stringLiteralEncodingCodePage: options.StringLiteralEncoding.CodePage,
            noResponseMode: noResponseMode,
            initialBranchPolicy: initialBranchPolicy)
        {
            Mode = options.Mode,
            StrictNamespaces = options.StrictNamespaces
        };
    }

    public static LinkRequest ToLinkRequest(LinkOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var placementMode = options.Mode switch
        {
            LinkMode.IgnoreSingleOrg => LinkPlacementMode.IgnoreSingleOrg,
            LinkMode.SingleOrgBase => LinkPlacementMode.SingleOrgBase,
            LinkMode.RespectAllOrg => LinkPlacementMode.RespectAllOrg,
            LinkMode.IgnoreAllOrg => LinkPlacementMode.IgnoreAllOrg,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Mode, "Unknown link mode.")
        };

        return new LinkRequest(
            mode: placementMode,
            firstSourceName: options.FirstSourceName,
            concatenationOrder: options.ConcatenationOrder,
            entryLabel: options.EntryLabel,
            entryAddress: options.EntryAddress)
        {
            ForceTraditional = options.ForceTraditional,
            NamespacePlacements = options.NamespacePlacements
        };
    }
}
