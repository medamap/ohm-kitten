using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerModeATests
{
    [Fact]
    public void SingleObjectKeepsBytesFromZero()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", LinkFixtures.SingleAbs(0x100, 0x3E, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0x3E, 0x00 }, image.CopyBytes());
    }

    [Fact]
    public void NumericOrgsAreIgnoredAcrossObjects()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x500, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x100, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void MultipleAbsoluteSegmentsAreTolerated()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("low", 0x100, 0x01),
            LinkFixtures.AbsSegment("high", 0x8000, 0x02),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0x01, 0x02 }, image.CopyBytes());
    }

    [Fact]
    public void GroupsConcatenateInOrdinalOrderWithAlignment()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("w", "WORKGROUP", "W1", 4, 0xAA),
            LinkFixtures.RelocSegment("c", "FUNCTION", "F1", 16, 0xBB),
        }));
        var second = LinkFixtures.Named("second", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "FUNCTION", "F2", 16, 0xCC),
        }));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(3, images.Count);
        Assert.Equal(0, images[0].StartAddress.Value);
        Assert.Equal(new byte[] { 0xBB }, images[0].CopyBytes());
        Assert.Equal(16, images[1].StartAddress.Value);
        Assert.Equal(new byte[] { 0xCC }, images[1].CopyBytes());
        Assert.Equal(20, images[2].StartAddress.Value);
        Assert.Equal(new byte[] { 0xAA }, images[2].CopyBytes());
        Assert.Equal(0, result.Value.Symbols["F1"]);
        Assert.Equal(16, result.Value.Symbols["F2"]);
        Assert.Equal(20, result.Value.Symbols["W1"]);
    }

    [Fact]
    public void FloatersFollowGroupsTightly()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("abs", 0x4000, 0xAA),
            LinkFixtures.RelocSegment("rel", "G", "E", 8, 0xBB),
            LinkFixtures.UnassignedSegment("plain", 0xCC),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0xBB, 0xAA, 0xCC }, image.CopyBytes());
    }

    [Fact]
    public void EntrySettingsAreIgnored()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg, entryLabel: "START"));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.EntryPoint);
    }

    [Fact]
    public void AddressOverflowFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.UnassignedSegment("fill", new byte[65535]),
            LinkFixtures.UnassignedSegment("extra", 0x01, 0x02),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_ADDRESS_OVERFLOW", result.Error.Code);
    }
}
