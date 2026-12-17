using OhmKitten.Common.Domain;
using OhmKitten.ObjectIO.Domain;
using Xunit;

namespace OhmKitten.ObjectIO.Tests;

public sealed class ListingModelTests
{
    [Fact]
    public void ListingLineKeepsParts()
    {
        var provenance = ListingFixtures.TrivialProvenance("main", 3);

        var line = new ListingLine("main", 3, "LABEL:  LD    A,0", new Address(0x3000), new byte[] { 0xAF }, provenance);

        Assert.Equal("main", line.SourceName);
        Assert.Equal(3, line.LineNumber);
        Assert.Equal("LABEL:  LD    A,0", line.Text);
        Assert.Equal(new Address(0x3000), line.Address);
        Assert.Equal(new byte[] { 0xAF }, line.Bytes.ToArray());
        Assert.Same(provenance, line.Provenance);
    }

    [Fact]
    public void ListingLineCopiesBytesDefensively()
    {
        var bytes = new byte[] { 0x01, 0x02 };

        var line = new ListingLine("main", 1, "DB 1,2", new Address(0x3000), bytes, ListingFixtures.TrivialProvenance("main", 1));
        bytes[0] = 0xFF;

        Assert.Equal(new byte[] { 0x01, 0x02 }, line.Bytes.ToArray());
    }

    [Fact]
    public void ListingLineAllowsByteLessLinesWithOrWithoutAddress()
    {
        var withAddress = ListingFixtures.CommentLine("main", 1, "; comment", 0x3000);
        var withoutAddress = ListingFixtures.CommentLine("main", 2, "; comment");

        Assert.Empty(withAddress.Bytes.ToArray());
        Assert.Equal(new Address(0x3000), withAddress.Address);
        Assert.Null(withoutAddress.Address);
    }

    [Fact]
    public void ListingLineAllowsBytesWithoutAddress()
    {
        var line = new ListingLine("main", 1, "DB 1", null, new byte[] { 0x01 }, ListingFixtures.TrivialProvenance("main", 1));

        Assert.Null(line.Address);
        Assert.Equal(new byte[] { 0x01 }, line.Bytes.ToArray());
    }

    [Fact]
    public void ListingLineRejectsEmptySourceName()
    {
        Assert.Throws<ArgumentException>(() => ListingFixtures.DataLine(" ", 1, "RET", 0x3000, new byte[] { 0xC9 }));
    }

    [Fact]
    public void ListingLineRejectsZeroLineNumber()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ListingFixtures.DataLine("main", 0, "RET", 0x3000, new byte[] { 0xC9 }));
    }

    [Fact]
    public void ListingLineRejectsNullText()
    {
        Assert.Throws<ArgumentNullException>(() => new ListingLine(
            "main", 1, null!, new Address(0x3000), new byte[] { 0xC9 }, ListingFixtures.TrivialProvenance("main", 1)));
    }

    [Fact]
    public void ListingLineRejectsTextContainingLineFeed()
    {
        Assert.Throws<ArgumentException>(() => ListingFixtures.DataLine("main", 1, "RET\nRET", 0x3000, new byte[] { 0xC9 }));
    }

    [Fact]
    public void ListingLineRejectsNullProvenance()
    {
        Assert.Throws<ArgumentNullException>(() => new ListingLine(
            "main", 1, "RET", new Address(0x3000), new byte[] { 0xC9 }, null!));
    }

    [Fact]
    public void ListingLineRejectsBytesBeyondAddressSpace()
    {
        Assert.Throws<ArgumentException>(() => ListingFixtures.DataLine("main", 1, "DB 1,2", 0xFFFF, new byte[] { 0x01, 0x02 }));
    }

    [Fact]
    public void ListingLineAcceptsBytesEndingAtAddressSpaceEnd()
    {
        var line = ListingFixtures.DataLine("main", 1, "RET", 0xFFFF, new byte[] { 0xC9 });

        Assert.Equal(new byte[] { 0xC9 }, line.Bytes.ToArray());
    }

    [Fact]
    public void ListingDocumentKeepsParts()
    {
        var first = ListingFixtures.CommentLine("main", 1, "; head");
        var second = ListingFixtures.DataLine("main", 2, "RET", 0x3000, new byte[] { 0xC9 });

        var document = new ListingDocument(ListingFixtures.Credits, 2, new[] { first, second });

        Assert.Equal(ListingFixtures.Credits, document.Credits);
        Assert.Equal(2, document.Pass);
        Assert.Equal(new[] { first, second }, document.Lines.ToArray());
    }

    [Fact]
    public void ListingDocumentAllowsEmptyLines()
    {
        var document = new ListingDocument(ListingFixtures.Credits, 2, Array.Empty<ListingLine>());

        Assert.Empty(document.Lines);
    }

    [Fact]
    public void ListingDocumentRejectsEmptyCredits()
    {
        Assert.Throws<ArgumentException>(() => new ListingDocument(" ", 2, Array.Empty<ListingLine>()));
    }

    [Fact]
    public void ListingDocumentRejectsPassOutsideOneAndTwo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ListingDocument(ListingFixtures.Credits, 0, Array.Empty<ListingLine>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ListingDocument(ListingFixtures.Credits, 3, Array.Empty<ListingLine>()));
    }

    [Fact]
    public void ListingDocumentRejectsNullLines()
    {
        Assert.Throws<ArgumentNullException>(() => new ListingDocument(ListingFixtures.Credits, 2, null!));
    }

    [Fact]
    public void ListingDocumentRejectsNullLineItems()
    {
        Assert.Throws<ArgumentException>(() => new ListingDocument(ListingFixtures.Credits, 2, new ListingLine[] { null! }));
    }

    [Fact]
    public void ListingOptionsDefaultToSwitchesOffWithWidthEight()
    {
        var options = new ListingOptions();

        Assert.False(options.ListAddressesWithoutObject);
        Assert.False(options.ExpandTabsInListing);
        Assert.Equal(8, options.TabWidth);
    }

    [Fact]
    public void ListingOptionsRejectsNonPositiveTabWidth()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ListingOptions { TabWidth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ListingOptions { TabWidth = -4 });
    }
}
