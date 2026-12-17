namespace OhmKitten.Options.Domain;

/// <summary>Maps typed switches to the original single-character source aliases.</summary>
public static class AssemblerSwitchAliases
{
    public static char ToSourceCharacter(AssemblerSwitch assemblerSwitch) => assemblerSwitch switch
    {
        AssemblerSwitch.ListAddressesWithoutObject => 'A',
        AssemblerSwitch.StopBatchOnError => 'B',
        AssemblerSwitch.ColonAsDataSeparator => 'C',
        AssemblerSwitch.AllowLowerCaseMnemonics => 'K',
        AssemblerSwitch.CheckUndefinedInLabelDefinitions => 'L',
        AssemblerSwitch.AllowMultiStatement => 'M',
        AssemblerSwitch.SaveObjectPerFileInSplitAssembly => 'S',
        AssemblerSwitch.ExpandTabsInListing => 'T',
        AssemblerSwitch.MultiplicativePrecedence => 'Y',
        AssemblerSwitch.ListInPass1 => '1',
        AssemblerSwitch.ConfirmBeforeSave => '?',
        AssemblerSwitch.AllowPercentLeadingSymbols => '%',
        _ => throw new ArgumentOutOfRangeException(nameof(assemblerSwitch), assemblerSwitch, "Unknown assembler switch.")
    };

    public static bool TryFromSourceCharacter(char sourceCharacter, out AssemblerSwitch assemblerSwitch)
    {
        assemblerSwitch = sourceCharacter switch
        {
            'A' => AssemblerSwitch.ListAddressesWithoutObject,
            'B' => AssemblerSwitch.StopBatchOnError,
            'C' => AssemblerSwitch.ColonAsDataSeparator,
            'K' => AssemblerSwitch.AllowLowerCaseMnemonics,
            'L' => AssemblerSwitch.CheckUndefinedInLabelDefinitions,
            'M' => AssemblerSwitch.AllowMultiStatement,
            'S' => AssemblerSwitch.SaveObjectPerFileInSplitAssembly,
            'T' => AssemblerSwitch.ExpandTabsInListing,
            'Y' => AssemblerSwitch.MultiplicativePrecedence,
            '1' => AssemblerSwitch.ListInPass1,
            '?' => AssemblerSwitch.ConfirmBeforeSave,
            '%' => AssemblerSwitch.AllowPercentLeadingSymbols,
            _ => default
        };

        return sourceCharacter is 'A' or 'B' or 'C' or 'K' or 'L' or 'M' or 'S' or 'T' or 'Y' or '1' or '?' or '%';
    }
}
