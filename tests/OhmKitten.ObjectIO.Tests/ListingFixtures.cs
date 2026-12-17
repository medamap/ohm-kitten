using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;

namespace OhmKitten.ObjectIO.Tests;

internal static class ListingFixtures
{
    public const string Credits = "原作者：大貫信昭（OHM-Z80）、監督：ぽっぽ、マネージャー：藤堂胡桃、実装担当：雪代 晶、ピック";

    public static LineProvenance TrivialProvenance(string sourceName, int line) =>
        LineProvenance.FromOrigin(new SourceLocation(sourceName, line, 1));

    public static ListingLine DataLine(
        string sourceName,
        int lineNumber,
        string text,
        ushort address,
        byte[] bytes,
        LineProvenance? provenance = null) =>
        new(
            sourceName,
            lineNumber,
            text,
            new Address(address),
            bytes,
            provenance ?? TrivialProvenance(sourceName, lineNumber));

    public static ListingLine CommentLine(
        string sourceName,
        int lineNumber,
        string text,
        ushort? address = null,
        LineProvenance? provenance = null) =>
        new(
            sourceName,
            lineNumber,
            text,
            address.HasValue ? new Address(address.Value) : null,
            ReadOnlySpan<byte>.Empty,
            provenance ?? TrivialProvenance(sourceName, lineNumber));

    public static ListingDocument Document(int pass, params ListingLine[] lines) =>
        new(Credits, pass, lines);

    public static ExpansionFrame MacroFrame(
        string macroName,
        SourceLocation callLocation,
        SourceLocation definitionLocation) =>
        ExpansionFrame.FromParts(
            ExpansionKind.Macro,
            new ExpansionId(1),
            new MacroDefinitionId(1),
            macroName,
            callLocation,
            definitionLocation);

    public static ExpansionFrame RepeatFrame(
        SourceLocation callLocation,
        SourceLocation definitionLocation) =>
        ExpansionFrame.FromParts(
            ExpansionKind.Repeat,
            new ExpansionId(2),
            new MacroDefinitionId(2),
            string.Empty,
            callLocation,
            definitionLocation);
}
