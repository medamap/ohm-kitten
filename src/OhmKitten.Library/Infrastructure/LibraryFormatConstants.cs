namespace OhmKitten.Library.Infrastructure;

/// <summary>Fixed values of the native OHML library format (refinements §B).</summary>
internal static class LibraryFormatConstants
{
    public static readonly byte[] Magic = [(byte)'O', (byte)'H', (byte)'M', (byte)'L'];

    public const ushort FormatVersion = 1;

    // All flag bits are reserved; a file must carry zero.
    public const ushort FlagsReservedMask = 0xFFFF;

    // Section kinds follow the §B listing order; kind 0 is reserved and never emitted.
    public const ushort SectionModules = 1;

    public const ushort SectionIndex = 2;

    public const int SectionHeaderSize = 6;

    public const int ChecksumSize = 4;
}
