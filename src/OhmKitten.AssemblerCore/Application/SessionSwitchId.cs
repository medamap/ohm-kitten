namespace OhmKitten.AssemblerCore.Application;

/// <summary>The 12 assembler switches tracked by <see cref="AssemblySession"/> (design v1.0 §6).</summary>
public enum SessionSwitchId
{
    /// <summary>Switch A: show addresses for lines without emitted bytes in listing.</summary>
    ListAddressesWithoutObject = 0,

    /// <summary>Switch B: stop batch assembly on error (mediated via Q6 interactive port).</summary>
    StopBatchOnError = 1,

    /// <summary>Switch C: allow ':' as a data separator in DB/DM/DW.</summary>
    ColonAsDataSeparator = 2,

    /// <summary>Switch K: allow lower-case mnemonics and register names.</summary>
    AllowLowerCaseMnemonics = 3,

    /// <summary>Switch L: check undefined symbols in label definitions (OFF also disables Phase error checks).</summary>
    CheckUndefinedInLabelDefinitions = 4,

    /// <summary>Switch M: allow multi-statement lines.</summary>
    AllowMultiStatement = 5,

    /// <summary>Switch S: save object per file in split assembly.</summary>
    SaveObjectPerFileInSplitAssembly = 6,

    /// <summary>Switch T: expand tab characters in listing output.</summary>
    ExpandTabsInListing = 7,

    /// <summary>Switch Y: give * and / higher precedence than + and -.</summary>
    MultiplicativePrecedence = 8,

    /// <summary>Switch 1: emit listing during pass 1 as well as pass 2.</summary>
    ListInPass1 = 9,

    /// <summary>Switch ?: ask confirmation before saving output (mediated via Q6 interactive port).</summary>
    ConfirmBeforeSave = 10,

    /// <summary>Switch %: allow '%' as a leading symbol character.</summary>
    AllowPercentLeadingSymbols = 11
}
