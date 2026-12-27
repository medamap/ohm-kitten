namespace OhmKitten.ObjectIO.Infrastructure;

/// <summary>Fixed values of the native OHMO object format (refinements §B).</summary>
internal static class ObjectFormatConstants
{
    public static readonly byte[] Magic = [(byte)'O', (byte)'H', (byte)'M', (byte)'O'];

    public const ushort FormatVersion = 1;

    public const ushort FlagsCreditIncluded = 0x0001;

    public const ushort FlagsReservedMask = 0xFFFE;

    // Section kinds follow the §B listing order; kind 0 is reserved and never emitted.
    public const ushort SectionCredit = 1;

    public const ushort SectionSegments = 2;

    public const ushort SectionSymbols = 3;

    public const ushort SectionExterns = 4;

    public const ushort SectionFixups = 5;

    public const ushort SectionSourceMap = 6;

    public const ushort SectionStrings = 7;

    public const ushort SectionMode = 8;

    public const int SectionHeaderSize = 6;

    public const int ChecksumSize = 4;

    public const byte PlacementUnassigned = 0;

    public const byte PlacementAbsolute = 1;

    public const byte PlacementRelocatable = 2;
    public const byte PlacementNamespace = 3;

    public const byte SymbolAbsolute = 0;

    public const byte SymbolInSegment = 1;

    public const byte FixupAbsolute = 0;

    public const byte FixupRelative = 1;

    // §B carries no slot for these metadata fields, so the reader restores a fixed default.
    public const string DefaultDialectVersion = "unknown";

    public const string DefaultGeneratorVersion = "unknown";

    // Fixed credit wording (§8.4) used when a file carries no CREDIT section.
    public const string FixedCredits = "原作者：大貫信昭（OHM-Z80）、監督：ぽっぽ、マネージャー：藤堂胡桃、実装担当：雪代 晶、ピック";
}
