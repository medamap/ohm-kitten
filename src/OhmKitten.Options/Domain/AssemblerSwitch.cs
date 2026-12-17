namespace OhmKitten.Options.Domain;

/// <summary>Typed identifiers for the twelve source-level assembler switches.</summary>
public enum AssemblerSwitch
{
    ListAddressesWithoutObject,
    StopBatchOnError,
    ColonAsDataSeparator,
    AllowLowerCaseMnemonics,
    CheckUndefinedInLabelDefinitions,
    AllowMultiStatement,
    SaveObjectPerFileInSplitAssembly,
    ExpandTabsInListing,
    MultiplicativePrecedence,
    ListInPass1,
    ConfirmBeforeSave,
    AllowPercentLeadingSymbols
}
