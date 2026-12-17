using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerModeDTests
{
    [Fact]
    public void PlacementMatchesModeA()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = new[]
        {
            LinkFixtures.Named("first", LinkFixtures.Object(new[]
            {
                LinkFixtures.AbsSegment("abs", 0x4000, 0xAA),
                LinkFixtures.RelocSegment("rel", "G", "E", 8, 0xBB),
            })),
        };

        var modeA = linker.Link(objects, LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));
        var modeD = linker.Link(
            objects,
            LinkFixtures.Request(LinkPlacementMode.IgnoreAllOrg, entryAddress: new Address(0)));

        Assert.True(modeA.IsSuccess);
        Assert.True(modeD.IsSuccess);
        var modeAImages = modeA.Value.Images;
        var modeDImages = modeD.Value.Images;
        Assert.Equal(modeAImages.Count, modeDImages.Count);
        for (var index = 0; index < modeAImages.Count; index++)
        {
            Assert.Equal(modeAImages[index].StartAddress, modeDImages[index].StartAddress);
            Assert.Equal(modeAImages[index].CopyBytes(), modeDImages[index].CopyBytes());
        }
    }

    [Fact]
    public void EntryAddressIsUsedDirectly()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreAllOrg, entryAddress: new Address(0x200)));

        Assert.True(result.IsSuccess);
        Assert.Equal(new Address(0x200), result.Value.EntryPoint);
    }

    [Fact]
    public void EntryLabelResolvesPublicSymbol()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x01) },
            new[] { LinkFixtures.PublicAt("START", "code", 1) });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreAllOrg, entryLabel: "START"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new Address(1), result.Value.EntryPoint);
    }

    [Fact]
    public void EntryLabelResolvesGroupEntry()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("code", "FUNCTION", "FUNC1", 16, 0x00),
        });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreAllOrg, entryLabel: "FUNC1"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new Address(0), result.Value.EntryPoint);
    }

    [Fact]
    public void UnknownEntryLabelFails()
    {
        var linker = LinkFixtures.DefaultLinker();

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", LinkFixtures.SingleAbs(0x100, 0x00)) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreAllOrg, entryLabel: "MISSING"));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_NO_ENTRY", result.Error.Code);
    }

    [Fact]
    public void OutOfRangeEntryLabelFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            new[] { LinkFixtures.PublicAbs("BIG", 0x1_0000) });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.IgnoreAllOrg, entryLabel: "BIG"));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_NO_ENTRY", result.Error.Code);
    }
}
