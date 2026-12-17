namespace OhmKitten.Options.Domain;

/// <summary>ORG handling mode selected for a link operation.</summary>
public enum LinkMode
{
    IgnoreSingleOrg,
    SingleOrgBase,
    RespectAllOrg,
    IgnoreAllOrg
}

/// <summary>Maps typed link modes to the design's original a-d notation.</summary>
public static class LinkModeCodes
{
    public static char ToCode(LinkMode mode) => mode switch
    {
        LinkMode.IgnoreSingleOrg => 'a',
        LinkMode.SingleOrgBase => 'b',
        LinkMode.RespectAllOrg => 'c',
        LinkMode.IgnoreAllOrg => 'd',
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown link mode.")
    };

    public static bool TryFromCode(char code, out LinkMode mode)
    {
        mode = code switch
        {
            'a' => LinkMode.IgnoreSingleOrg,
            'b' => LinkMode.SingleOrgBase,
            'c' => LinkMode.RespectAllOrg,
            'd' => LinkMode.IgnoreAllOrg,
            _ => default
        };

        return code is 'a' or 'b' or 'c' or 'd';
    }
}
