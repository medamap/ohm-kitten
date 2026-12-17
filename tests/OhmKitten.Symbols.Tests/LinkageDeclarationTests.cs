using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class LinkageDeclarationTests
{
    [Fact]
    public void SnapshotsCarryNameAndLocation()
    {
        var linkage = new ModuleLinkage();
        var location = new SourceLocation("main", 4, 2);
        linkage.DeclarePublic("OUT", location);

        var declaration = Assert.Single(linkage.GetPublicDeclarations());

        Assert.Equal("OUT", declaration.Name);
        Assert.Equal(location, declaration.Location);
        Assert.True(declaration.IsValid);
    }

    [Fact]
    public void MissingLocationStaysValid()
    {
        var linkage = new ModuleLinkage();
        linkage.DeclareExtern("IN", null);

        var declaration = Assert.Single(linkage.GetExternDeclarations());

        Assert.Equal("IN", declaration.Name);
        Assert.Null(declaration.Location);
        Assert.True(declaration.IsValid);
    }

    [Fact]
    public void DefaultDeclarationIsInvalid()
    {
        Assert.False(default(LinkageDeclaration).IsValid);
        Assert.Equal(string.Empty, default(LinkageDeclaration).Name);
    }

    [Fact]
    public void EqualDeclarationsAreEqual()
    {
        var location = new SourceLocation("main", 4, 2);
        var leftLinkage = new ModuleLinkage();
        leftLinkage.DeclarePublic("OUT", location);
        var rightLinkage = new ModuleLinkage();
        rightLinkage.DeclarePublic("OUT", location);
        var otherLinkage = new ModuleLinkage();
        otherLinkage.DeclarePublic("OTHER", location);

        var left = Assert.Single(leftLinkage.GetPublicDeclarations());
        var right = Assert.Single(rightLinkage.GetPublicDeclarations());
        var other = Assert.Single(otherLinkage.GetPublicDeclarations());

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, other);
        Assert.True(left == right);
        Assert.True(left != other);
    }
}
