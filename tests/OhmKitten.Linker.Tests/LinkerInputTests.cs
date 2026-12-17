using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerInputTests
{
    [Fact]
    public void NullArgumentsAreRejected()
    {
        var linker = LinkFixtures.DefaultLinker();
        var request = LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg);

        Assert.Throws<ArgumentNullException>(() => linker.Link(null!, request));
        Assert.Throws<ArgumentNullException>(() => linker.Link(
            new[] { LinkFixtures.Named("a", LinkFixtures.SingleAbs(0x100, 0x00)) }, null!));
    }

    [Fact]
    public void NullItemsAreRejected()
    {
        var linker = LinkFixtures.DefaultLinker();
        var request = LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg);

        Assert.Throws<ArgumentException>(() => linker.Link(new NamedSourceObject[] { null! }, request));
    }

    [Fact]
    public void EmptyInputFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var result = linker.Link(
            Array.Empty<NamedSourceObject>(),
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_NO_INPUT", result.Error.Code);
    }

    [Fact]
    public void DuplicateSourceNamesFail()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("dup", LinkFixtures.SingleAbs(0x100, 0x00));
        var second = LinkFixtures.Named("dup", LinkFixtures.SingleAbs(0x200, 0x01));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_DUPLICATE_SOURCE", result.Error.Code);
    }

    [Fact]
    public void UnknownFirstSourceFails()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("a", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.SingleOrgBase, first: "missing"));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_BAD_ORDER", result.Error.Code);
    }

    [Fact]
    public void UnknownOrderNameFails()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("a", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg, order: new[] { "missing" }));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_BAD_ORDER", result.Error.Code);
    }

    [Fact]
    public void DuplicatedOrderNameFails()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("a", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg, order: new[] { "a", "a" }));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_BAD_ORDER", result.Error.Code);
    }

    [Fact]
    public void OrderReordersPlacement()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x200, 0xBB));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg, order: new[] { "second", "first" }));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0xBB, 0xAA }, image.CopyBytes());
    }

    [Fact]
    public void UnlistedSourcesFollowInInputOrder()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.SingleAbs(0x100, 0xAA));
        var second = LinkFixtures.Named("second", LinkFixtures.SingleAbs(0x200, 0xBB));
        var third = LinkFixtures.Named("third", LinkFixtures.SingleAbs(0x300, 0xCC));

        var result = linker.Link(
            new[] { first, second, third },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg, order: new[] { "third" }));

        Assert.True(result.IsSuccess);
        var image = Assert.Single(result.Value.Images);
        Assert.Equal(new byte[] { 0xCC, 0xAA, 0xBB }, image.CopyBytes());
    }

    [Fact]
    public void LinkingTwiceYieldsIdenticalBytes()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = new[]
        {
            LinkFixtures.Named("a", LinkFixtures.Object(new[]
            {
                LinkFixtures.RelocSegment("code", "FUNCTION", "F1", 16, 0x01, 0x02),
                LinkFixtures.AbsSegment("vec", 0x100, 0x03),
            })),
            LinkFixtures.Named("b", LinkFixtures.Object(new[]
            {
                LinkFixtures.RelocSegment("code", "FUNCTION", "F2", 16, 0x04),
            })),
        };
        var request = LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg);

        var first = linker.Link(objects, request);
        var second = linker.Link(objects, request);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(
            first.Value.Images.Select(image => image.CopyBytes()).ToArray(),
            second.Value.Images.Select(image => image.CopyBytes()).ToArray());
    }
}
