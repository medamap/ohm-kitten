using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerModeBTests
{
    [Fact]
    public void FirstSourceKeepsItsOrgAndOthersFollow()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x500, 0xBB));

        var result = linker.Link(
            new[] { second, first },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first"));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0x100, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void ConcatenationOrderAppliesAfterFirst()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x200, 0xBB));
        var third = LinkFixtures.Named("third", LinkFixtures.SingleAbs(0x300, 0xCC));

        var result = linker.Link(
            new[] { first, second, third },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first", order: new[] { "third", "second" }));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0xAA, 0xCC, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void BaseComesFromFirstAbsoluteInSegmentOrder()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("high", 0x8000, 0xAA),
            LinkFixtures.AbsSegment("low", 0x100, 0xBB),
        }));

        var result = linker.Link(
            new[] { first },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first"));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(0x100, images[0].StartAddress.Value);
        Assert.Equal(0x8000, images[1].StartAddress.Value);
    }

    [Fact]
    public void MissingBaseFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "G", "E", 1, 0xAA),
        }));

        var result = linker.Link(
            new[] { first },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first"));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_NO_BASE", result.Error.Code);
    }

    [Fact]
    public void GroupsArePlacedInTheBaseRegion()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "G", "E", 16, 0xBB),
        }));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first"));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(0x100, images[0].StartAddress.Value);
        Assert.Equal(0x110, images[1].StartAddress.Value);
        Assert.Equal(0x110, result.Value.Symbols["E"]);
    }

    [Fact]
    public void FirstSourceOverlapFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("a", 0x100, 0xAA),
            LinkFixtures.AbsSegment("b", 0x100, 0xBB),
        }));

        var result = linker.Link(
            new[] { first },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first"));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_OVERLAP", result.Error.Code);
    }

    [Fact]
    public void FirstSourceUnassignedFollowsGroups()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("abs", 0x100, 0xAA),
            LinkFixtures.UnassignedSegment("plain", 0xBB),
        }));

        var result = linker.Link(
            new[] { first },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "first"));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0x100, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, image.CopyBytes());
    }
}
