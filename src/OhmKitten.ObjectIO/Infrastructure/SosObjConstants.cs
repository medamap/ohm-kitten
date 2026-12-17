namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>
/// Provisional S-OS .OBJ header layout (design §7.3 fixes only the 18-byte header size).
/// All multi-byte integers are little-endian. Field assignments are provisional until
/// original-hardware sampling (§D.2) confirms the THE SENTINEL distribution layout.
/// </summary>
internal static class SosObjConstants
{
    public const int HeaderSize = 18;

    public const int LoadAddressOffset = 0;

    public const int BodySizeOffset = 2;

    public const int EntryAddressOffset = 6;

    public const int ReservedOffset = 8;

    public const int ReservedSize = 10;
}
