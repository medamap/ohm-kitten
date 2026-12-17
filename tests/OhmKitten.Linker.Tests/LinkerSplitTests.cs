using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerSplitTests
{
    [Fact]
    public void AlignmentGapSplitsImages()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "G", "E1", 16, 0xAA),
        }));
        var second = LinkFixtures.Named("second", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("c", "G", "E2", 16, 0xBB),
        }));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(0, images[0].StartAddress.Value);
        Assert.Equal(16, images[1].StartAddress.Value);
    }

    [Fact]
    public void TightSegmentsMergeIntoOneImage()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x300, 0xAA, 0xAB));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x100, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(0, image.StartAddress.Value);
        Assert.Equal(new byte[] { 0xAA, 0xAB, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void ImagesSortByAddress()
    {
        var linker = LinkFixtures.DefaultLinker();
        var high = LinkFixtures.Named("high", LinkFixtures.SingleAbs(0x8000, 0xAA));
        var low = LinkFixtures.Named("low", LinkFixtures.SingleAbs(0x100, 0xBB));

        var result = linker.Link(
            new[] { high, low },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(0x100, images[0].StartAddress.Value);
        Assert.Equal(0x8000, images[1].StartAddress.Value);
    }

    [Fact]
    public void EmptySegmentsEmitNoImagesButKeepSymbols()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("empty", 0x100) },
            publics: new[] { LinkFixtures.PublicAt("MARK", "empty", 0) });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Images);
        Assert.Equal(0x100, result.Value.Symbols["MARK"]);
    }

    [Fact]
    public void EmptySegmentNeverOverlaps()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.AbsSegment("code", 0x100, 0xAA),
            LinkFixtures.AbsSegment("empty", 0x100),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0xAA }, image.CopyBytes());
    }

    [Fact]
    public void GapBytesAreNeverEmitted()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x104, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(new byte[] { 0xAA }, images[0].CopyBytes());
        Assert.Equal(new byte[] { 0xBB }, images[1].CopyBytes());
    }
}
