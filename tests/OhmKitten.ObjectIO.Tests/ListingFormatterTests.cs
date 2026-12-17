using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.ObjectIO.Infrastructure;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class ListingFormatterTests
{
    [Fact]
    public void EmptyDocumentRendersHeaderOnly()
    {
        var formatter = CreateFormatter();

        var text = formatter.Format(ListingFixtures.Document(2), new ListingOptions());

        Assert.Equal(
            "; OHM-Z80 assembly listing (pass 2)\n"
            + "; " + ListingFixtures.Credits + "\n",
            text);
    }

    [Fact]
    public void PassOneDocumentLabelsPassOne()
    {
        var formatter = CreateFormatter();

        var text = formatter.Format(ListingFixtures.Document(1), new ListingOptions());

        Assert.StartsWith("; OHM-Z80 assembly listing (pass 1)\n", text);
    }

    [Fact]
    public void PipelineExampleRendersGoldenListing()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.CommentLine("main", 1, "        ORG   $3000", 0x3000),
            ListingFixtures.DataLine("main", 2, "LABEL:  LD    A,0", 0x3000, new byte[] { 0xAF }),
            ListingFixtures.DataLine("main", 3, "        RET", 0x3001, new byte[] { 0xC9 }),
            ListingFixtures.CommentLine("main", 4, "        END", 0x3002));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Equal(
            "; OHM-Z80 assembly listing (pass 2)\n"
            + "; " + ListingFixtures.Credits + "\n"
            + "                            ORG   $3000\n"
            + "3000  AF            LABEL:  LD    A,0\n"
            + "3001  C9                    RET\n"
            + "                            END\n",
            text);
    }

    [Fact]
    public void SwitchAOffHidesAddressesOfByteLessRows()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.CommentLine("main", 1, "; comment", 0x3000));

        var text = formatter.Format(document, new ListingOptions { ListAddressesWithoutObject = false });

        Assert.Contains("\n                    ; comment\n", text);
    }

    [Fact]
    public void SwitchAOnShowsAddressesOfByteLessRows()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.CommentLine("main", 1, "        ORG   $3000", 0x3000));

        var text = formatter.Format(document, new ListingOptions { ListAddressesWithoutObject = true });

        Assert.Contains("\n3000                        ORG   $3000\n", text);
    }

    [Fact]
    public void SwitchAOnLeavesRowsWithoutAddressBlank()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.CommentLine("main", 1, "; comment"));

        var text = formatter.Format(document, new ListingOptions { ListAddressesWithoutObject = true });

        Assert.Contains("\n                    ; comment\n", text);
    }

    [Fact]
    public void DataRowsAlwaysShowTheirAddress()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "RET", 0x3000, new byte[] { 0xC9 }));

        var text = formatter.Format(document, new ListingOptions { ListAddressesWithoutObject = false });

        Assert.Contains("\n3000  C9            RET\n", text);
    }

    [Fact]
    public void DataRowsWithoutAddressShowBytesOnly()
    {
        var formatter = CreateFormatter();
        var line = new ListingLine(
            "main", 1, "DB 1", null, new byte[] { 0x01 }, ListingFixtures.TrivialProvenance("main", 1));
        var document = ListingFixtures.Document(2, line);

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("\n      01            DB 1\n", text);
    }

    [Fact]
    public void LongByteRunsContinueOnFollowingRows()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "        DB 1,2,3,4,5,6", 0x3000, new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 }));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("\n3000  01 02 03 04           DB 1,2,3,4,5,6\n3004  05 06\n", text);
    }

    [Fact]
    public void ExactMultipleOfRowWidthLeavesNoEmptyContinuation()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine(
                "main", 1, "        DB 1,2,3,4,5,6,7,8", 0x3000,
                new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 }));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("\n3000  01 02 03 04           DB 1,2,3,4,5,6,7,8\n3004  05 06 07 08\n", text);
    }

    [Fact]
    public void ContinuationRowsCarryNoTrailingWhitespace()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "DB 1,2,3,4,5", 0x3000, new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 }));

        var text = formatter.Format(document, new ListingOptions());

        foreach (var row in text.Split('\n'))
        {
            Assert.Equal(row.TrimEnd(' ', '\t', '\r'), row);
        }
    }

    [Fact]
    public void BlankSourceLinesRenderAsBlankRows()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(2, ListingFixtures.CommentLine("main", 1, string.Empty));

        var text = formatter.Format(document, new ListingOptions());

        Assert.EndsWith(ListingFixtures.Credits + "\n\n", text);
    }

    [Fact]
    public void SwitchTOffKeepsTabsVerbatim()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "L1:\tLD\tA,0", 0x3000, new byte[] { 0xAF }));

        var text = formatter.Format(document, new ListingOptions { ExpandTabsInListing = false });

        Assert.Contains("\n3000  AF            L1:\tLD\tA,0\n", text);
    }

    [Fact]
    public void SwitchTOnExpandsTabsToEightColumnStops()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "L1:\tLD\tA,0", 0x3000, new byte[] { 0xAF }));

        var text = formatter.Format(document, new ListingOptions { ExpandTabsInListing = true });

        Assert.Contains("\n3000  AF            L1:     LD      A,0\n", text);
    }

    [Fact]
    public void TabWidthChangesExpansionStops()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "L1:\tLD\tA,0", 0x3000, new byte[] { 0xAF }));

        var text = formatter.Format(document, new ListingOptions { ExpandTabsInListing = true, TabWidth = 4 });

        Assert.Contains("\n3000  AF            L1: LD  A,0\n", text);
    }

    [Fact]
    public void CarriageReturnsPassThroughVerbatim()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "RET\r", 0x3000, new byte[] { 0xC9 }));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("RET\r\n", text);
    }

    [Fact]
    public void TrivialProvenanceEmitsNoAnnotations()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "RET", 0x3000, new byte[] { 0xC9 }));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Equal(2, CountRowsStartingWith(text, "; "));
    }

    [Fact]
    public void IncludeChainRendersOneRowPerStep()
    {
        var formatter = CreateFormatter();
        var provenance = LineProvenance.FromParts(
            new SourceLocation("lib", 10, 1),
            new[]
            {
                IncludeFrame.FromParts(new SourceLocation("main", 5, 1), "lib"),
                IncludeFrame.FromParts(new SourceLocation("lib", 2, 1), "detail"),
            },
            Array.Empty<ExpansionFrame>());
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("lib", 10, "RET", 0x3000, new byte[] { 0xC9 }, provenance));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("\n3000  C9            RET\n", text);
        Assert.Contains("\n; include: main:5:1 -> lib\n; include: lib:2:1 -> detail\n", text);
    }

    [Fact]
    public void MacroExpansionRendersCallAndDefinitionSites()
    {
        var formatter = CreateFormatter();
        var provenance = LineProvenance.FromOrigin(new SourceLocation("macros", 2, 1))
            .WithExpansion(ListingFixtures.MacroFrame(
                "PUSHALL",
                new SourceLocation("main", 7, 1),
                new SourceLocation("macros", 2, 1)));
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("macros", 2, "        PUSH BC", 0x3000, new byte[] { 0xC5 }, provenance));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("\n; expand: main:7:1 -> macros:2:1 (PUSHALL)\n", text);
    }

    [Fact]
    public void RepeatExpansionRendersRepeatMarker()
    {
        var formatter = CreateFormatter();
        var provenance = LineProvenance.FromOrigin(new SourceLocation("main", 10, 1))
            .WithExpansion(ListingFixtures.RepeatFrame(
                new SourceLocation("main", 9, 1),
                new SourceLocation("main", 10, 1)));
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 10, "        NOP", 0x3000, new byte[] { 0x00 }, provenance));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains("\n; expand: main:9:1 -> main:10:1 (REPT)\n", text);
    }

    [Fact]
    public void ProvenanceRowsFollowContinuationsAndKeepChainOrder()
    {
        var formatter = CreateFormatter();
        var provenance = LineProvenance.FromParts(
            new SourceLocation("macros", 2, 1),
            new[] { IncludeFrame.FromParts(new SourceLocation("main", 1, 1), "macros") },
            new[]
            {
                ListingFixtures.MacroFrame(
                    "OUTER",
                    new SourceLocation("main", 7, 1),
                    new SourceLocation("macros", 1, 1)),
                ListingFixtures.MacroFrame(
                    "INNER",
                    new SourceLocation("macros", 1, 5),
                    new SourceLocation("macros", 2, 1)),
            });
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine(
                "macros", 2, "        DB 1,2,3,4,5", 0x3000,
                new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 }, provenance));

        var text = formatter.Format(document, new ListingOptions());

        Assert.Contains(
            "3004  05\n"
            + "; include: main:1:1 -> macros\n"
            + "; expand: main:7:1 -> macros:1:1 (OUTER)\n"
            + "; expand: macros:1:5 -> macros:2:1 (INNER)\n",
            text);
    }

    [Fact]
    public void RowsKeepSessionOrderAcrossSources()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("lib", 3, "RET", 0x3001, new byte[] { 0xC9 }),
            ListingFixtures.DataLine("main", 1, "NOP", 0x3000, new byte[] { 0x00 }));

        var text = formatter.Format(document, new ListingOptions());

        Assert.True(
            text.IndexOf("RET", StringComparison.Ordinal) < text.IndexOf("NOP", StringComparison.Ordinal),
            "The formatter must not reorder rows.");
    }

    [Fact]
    public void OutputEndsWithExactlyOneLineFeed()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "RET", 0x3000, new byte[] { 0xC9 }));

        var text = formatter.Format(document, new ListingOptions());

        Assert.EndsWith("\n", text);
        Assert.False(text.EndsWith("\n\n", StringComparison.Ordinal));
        Assert.DoesNotContain("\r\n", text);
    }

    [Fact]
    public void FormatIsDeterministic()
    {
        var formatter = CreateFormatter();
        var document = ListingFixtures.Document(
            2,
            ListingFixtures.DataLine("main", 1, "RET", 0x3000, new byte[] { 0xC9 }));

        var first = formatter.Format(document, new ListingOptions());
        for (var round = 0; round < 25; round++)
        {
            Assert.Equal(first, formatter.Format(document, new ListingOptions()));
        }
    }

    [Fact]
    public void FormatRejectsNullDocument()
    {
        var formatter = CreateFormatter();

        Assert.Throws<ArgumentNullException>(() => formatter.Format(null!, new ListingOptions()));
    }

    [Fact]
    public void FormatRejectsNullOptions()
    {
        var formatter = CreateFormatter();

        Assert.Throws<ArgumentNullException>(() => formatter.Format(ListingFixtures.Document(2), null!));
    }

    private static IListingFormatter CreateFormatter()
    {
        using var provider = new ServiceCollection().AddObjectIO().BuildServiceProvider();
        return provider.GetRequiredService<IListingFormatter>();
    }

    private static int CountRowsStartingWith(string text, string prefix)
    {
        var count = 0;
        foreach (var row in text.Split('\n'))
        {
            if (row.StartsWith(prefix, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }
}
