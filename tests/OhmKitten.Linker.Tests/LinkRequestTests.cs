using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkRequestTests
{
    [Fact]
    public void DefaultsAreEmpty()
    {
        var request = new LinkRequest(LinkPlacementMode.IgnoreSingleOrg);

        Assert.Equal(LinkPlacementMode.IgnoreSingleOrg, request.Mode);
        Assert.Null(request.FirstSourceName);
        Assert.Empty(request.ConcatenationOrder);
        Assert.Null(request.EntryLabel);
        Assert.Null(request.EntryAddress);
    }

    [Fact]
    public void ModeCNeedsNoFirstOrEntry()
    {
        var request = new LinkRequest(LinkPlacementMode.RespectAllOrg);

        Assert.Equal(LinkPlacementMode.RespectAllOrg, request.Mode);
    }

    [Fact]
    public void UnknownModeIsRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => new LinkRequest((LinkPlacementMode)99));
    }

    [Fact]
    public void ModeBRequiresFirstSource()
    {
        Assert.Throws<ArgumentException>(() => new LinkRequest(LinkPlacementMode.SingleOrgBase));
    }

    [Fact]
    public void ModeBAcceptsFirstSource()
    {
        var request = new LinkRequest(LinkPlacementMode.SingleOrgBase, "main");

        Assert.Equal("main", request.FirstSourceName);
    }

    [Fact]
    public void ModeDRequiresExactlyOneEntry()
    {
        Assert.Throws<ArgumentException>(() => new LinkRequest(LinkPlacementMode.IgnoreAllOrg));
        Assert.Throws<ArgumentException>(() => new LinkRequest(
            LinkPlacementMode.IgnoreAllOrg, entryLabel: "START", entryAddress: new Address(0x100)));
    }

    [Fact]
    public void ModeDAcceptsEitherEntryForm()
    {
        var byLabel = new LinkRequest(LinkPlacementMode.IgnoreAllOrg, entryLabel: "START");
        var byAddress = new LinkRequest(LinkPlacementMode.IgnoreAllOrg, entryAddress: new Address(0x100));

        Assert.Equal("START", byLabel.EntryLabel);
        Assert.Equal(new Address(0x100), byAddress.EntryAddress);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankFirstSourceIsRejected(string first)
    {
        Assert.Throws<ArgumentException>(() => new LinkRequest(LinkPlacementMode.SingleOrgBase, first));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankEntryLabelIsRejected(string label)
    {
        Assert.Throws<ArgumentException>(() => new LinkRequest(LinkPlacementMode.IgnoreAllOrg, entryLabel: label));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankOrderNameIsRejected(string name)
    {
        Assert.Throws<ArgumentException>(() => new LinkRequest(
            LinkPlacementMode.IgnoreSingleOrg, concatenationOrder: new[] { "a", name }));
    }

    [Fact]
    public void EqualityComparesAllFields()
    {
        var left = new LinkRequest(LinkPlacementMode.SingleOrgBase, "main", new[] { "a", "b" });
        var same = new LinkRequest(LinkPlacementMode.SingleOrgBase, "main", new[] { "a", "b" });
        var otherMode = new LinkRequest(LinkPlacementMode.IgnoreSingleOrg, "main", new[] { "a", "b" });
        var otherFirst = new LinkRequest(LinkPlacementMode.SingleOrgBase, "sub", new[] { "a", "b" });
        var otherOrder = new LinkRequest(LinkPlacementMode.SingleOrgBase, "main", new[] { "b", "a" });

        Assert.Equal(left, same);
        Assert.True(left == same);
        Assert.False(left != same);
        Assert.Equal(left.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(left, otherMode);
        Assert.NotEqual(left, otherFirst);
        Assert.NotEqual(left, otherOrder);
        Assert.False(left.Equals(null));
        Assert.False(left.Equals("main"));
    }

    [Fact]
    public void EqualityIsCaseSensitive()
    {
        var left = new LinkRequest(LinkPlacementMode.SingleOrgBase, "main");
        var other = new LinkRequest(LinkPlacementMode.SingleOrgBase, "MAIN");

        Assert.NotEqual(left, other);
    }
}
