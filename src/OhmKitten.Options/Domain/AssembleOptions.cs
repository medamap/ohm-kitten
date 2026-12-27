using OhmKitten.Common.Domain;

namespace OhmKitten.Options.Domain;

/// <summary>Immutable configuration values for an assembly operation.</summary>
public sealed record AssembleOptions
{
    public AssemblyMode Mode { get; init; }

    public bool StrictNamespaces { get; init; }

    private CpuId _cpu = CpuId.Z80;
    private TextEncoding _sourceTextEncoding = TextEncoding.Utf8;
    private TextEncoding _stringLiteralEncoding = TextEncoding.ShiftJis;
    private InteractiveNoResponsePolicy? _interactiveNoResponsePolicy;

    /// <summary>The selected CPU identifier; defaults to Z80.</summary>
    public CpuId Cpu
    {
        get => _cpu;
        init => _cpu = value.IsValid
            ? value
            : throw new ArgumentException("A valid CPU identifier is required.", nameof(value));
    }

    /// <summary>Source text encoding; defaults to UTF-8 (code page 65001).</summary>
    public TextEncoding SourceTextEncoding
    {
        get => _sourceTextEncoding;
        init => _sourceTextEncoding = value.IsValid
            ? value
            : throw new ArgumentException("A valid source text encoding is required.", nameof(value));
    }

    /// <summary>DM/DB string literal encoding; defaults to Shift-JIS (code page 932).</summary>
    public TextEncoding StringLiteralEncoding
    {
        get => _stringLiteralEncoding;
        init => _stringLiteralEncoding = value.IsValid
            ? value
            : throw new ArgumentException("A valid string literal encoding is required.", nameof(value));
    }

    /// <summary>API overrides for switch A; null leaves source-level and default resolution to later stages.</summary>
    public bool? ListAddressesWithoutObject { get; init; }

    /// <summary>API overrides for switch B; null leaves source-level and default resolution to later stages.</summary>
    public bool? StopBatchOnError { get; init; }

    /// <summary>API overrides for switch C; null leaves source-level and default resolution to later stages.</summary>
    public bool? ColonAsDataSeparator { get; init; }

    /// <summary>API overrides for switch K; null leaves source-level and default resolution to later stages.</summary>
    public bool? AllowLowerCaseMnemonics { get; init; }

    /// <summary>API overrides for switch L; null leaves source-level and default resolution to later stages.</summary>
    public bool? CheckUndefinedInLabelDefinitions { get; init; }

    /// <summary>API overrides for switch M; null leaves source-level and default resolution to later stages.</summary>
    public bool? AllowMultiStatement { get; init; }

    /// <summary>API overrides for switch S; null leaves source-level and default resolution to later stages.</summary>
    public bool? SaveObjectPerFileInSplitAssembly { get; init; }

    /// <summary>API overrides for switch T; null leaves source-level and default resolution to later stages.</summary>
    public bool? ExpandTabsInListing { get; init; }

    /// <summary>API overrides for switch Y; null leaves source-level and default resolution to later stages.</summary>
    public bool? MultiplicativePrecedence { get; init; }

    /// <summary>API overrides for switch 1; null leaves source-level and default resolution to later stages.</summary>
    public bool? ListInPass1 { get; init; }

    /// <summary>API overrides for switch ?; null leaves source-level and default resolution to later stages.</summary>
    public bool? ConfirmBeforeSave { get; init; }

    /// <summary>API overrides for switch %; null leaves source-level and default resolution to later stages.</summary>
    public bool? AllowPercentLeadingSymbols { get; init; }

    /// <summary>Q6 behavior for unanswered interactive prompts; null leaves the policy unspecified.</summary>
    public InteractiveNoResponsePolicy? NoResponsePolicy
    {
        get => _interactiveNoResponsePolicy;
        init
        {
            if (value.HasValue && !Enum.IsDefined(typeof(InteractiveNoResponsePolicy), value.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown interactive no-response policy.");
            }

            _interactiveNoResponsePolicy = value;
        }
    }

    /// <summary>Returns the API override associated with a typed switch; null means unspecified.</summary>
    public bool? GetSwitchOverride(AssemblerSwitch assemblerSwitch) => assemblerSwitch switch
    {
        AssemblerSwitch.ListAddressesWithoutObject => ListAddressesWithoutObject,
        AssemblerSwitch.StopBatchOnError => StopBatchOnError,
        AssemblerSwitch.ColonAsDataSeparator => ColonAsDataSeparator,
        AssemblerSwitch.AllowLowerCaseMnemonics => AllowLowerCaseMnemonics,
        AssemblerSwitch.CheckUndefinedInLabelDefinitions => CheckUndefinedInLabelDefinitions,
        AssemblerSwitch.AllowMultiStatement => AllowMultiStatement,
        AssemblerSwitch.SaveObjectPerFileInSplitAssembly => SaveObjectPerFileInSplitAssembly,
        AssemblerSwitch.ExpandTabsInListing => ExpandTabsInListing,
        AssemblerSwitch.MultiplicativePrecedence => MultiplicativePrecedence,
        AssemblerSwitch.ListInPass1 => ListInPass1,
        AssemblerSwitch.ConfirmBeforeSave => ConfirmBeforeSave,
        AssemblerSwitch.AllowPercentLeadingSymbols => AllowPercentLeadingSymbols,
        _ => throw new ArgumentOutOfRangeException(nameof(assemblerSwitch), assemblerSwitch, "Unknown assembler switch.")
    };
}
