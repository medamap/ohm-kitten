using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerModeCTests
{
    [Fact]
    public void SingleObjectIsIdentity()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", LinkFixtures.SingleAbs(0x1234, 0x3E, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0x1234, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0x3E, 0x00 }, image.CopyBytes());
    }

    [Fact]
    public void DisjointOrgsStayAndSplit()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x200, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(0x100, images[0].StartAddress.Value);
        Assert.Equal(0x200, images[1].StartAddress.Value);
    }

    [Fact]
    public void AdjacentOrgsMerge()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x101, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void OverlapAcrossObjectsFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x100, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_OVERLAP", result.Error.Code);
    }

    [Fact]
    public void OverlapWithinOneObjectFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("a", 0x100, 0xAA, 0xAB),
            LinkFixtures.AbsSegment("b", 0x101, 0xBB),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_OVERLAP", result.Error.Code);
    }

    [Fact]
    public void MixedObjectFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("abs", 0x100, 0xAA),
            LinkFixtures.RelocSegment("rel", "G", "E", 1, 0xBB),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_CONFLICT", result.Error.Code);
    }

    [Fact]
    public void SeparateGroupObjectsFollowAbsolutes()
    {
        var linker = LinkFixtures.DefaultLinker();
        var abs = LinkFixtures.Named("abs", LinkFixtures.SingleAbs(0x100, 0xAA));
        var rel = LinkFixtures.Named("rel", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "G", "E", 16, 0xBB),
        }));

        var result = linker.Link(
            new[] { abs, rel },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(0x100, images[0].StartAddress.Value);
        Assert.Equal(0x110, images[1].StartAddress.Value);
        Assert.Equal(0x110, result.Value.Symbols["E"]);
    }

    [Fact]
    public void GroupsWithoutAbsolutesStartAtZero()
    {
        var linker = LinkFixtures.DefaultLinker();
        var rel = LinkFixtures.Named("rel", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "G", "E", 16, 0xBB),
        }));

        var result = linker.Link(
            new[] { rel },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0, image.StartAddress.Value);
        Assert.Equal(0, result.Value.Symbols["E"]);
    }

    [Fact]
    public void UnassignedFollowsGroups()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Named("only", LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("abs", 0x100, 0xAA),
            LinkFixtures.UnassignedSegment("plain", 0xBB),
        }));

        var result = linker.Link(
            new[] { objects },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0x100, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0xAA, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void EntryIsNull()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.EntryPoint);
    }
}
