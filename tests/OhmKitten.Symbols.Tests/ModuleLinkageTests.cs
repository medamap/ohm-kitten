using OhmKitten.Common.Domain;
using OhmKitten.Symbols.Domain;
using Xunit;

namespace OhmKitten.Symbols.Tests;

public sealed class ModuleLinkageTests
{
    private static readonly SourceLocation FirstLocation = new("main", 2, 1);
    private static readonly SourceLocation SecondLocation = new("main", 9, 3);

    [Fact]
    public void ArgumentsAreValidated()
    {
        var linkage = new ModuleLinkage();
        SourceLocation? invalidLocation = new SourceLocation();

        Assert.Throws<ArgumentNullException>(() => linkage.DeclarePublic(null!, null));
        Assert.Throws<ArgumentException>(() => linkage.DeclarePublic(string.Empty, null));
        Assert.Throws<ArgumentException>(() => linkage.DeclarePublic("   ", null));
        Assert.Throws<ArgumentException>(() => linkage.DeclarePublic("X", invalidLocation));
        Assert.Throws<ArgumentNullException>(() => linkage.DeclareExtern(null!, null));
        Assert.Throws<ArgumentException>(() => linkage.DeclareExtern(string.Empty, null));
        Assert.Throws<ArgumentException>(() => linkage.DeclareExtern("   ", null));
        Assert.Throws<ArgumentException>(() => linkage.DeclareExtern("X", invalidLocation));
        Assert.Throws<ArgumentNullException>(() => linkage.IsPublic(null!));
        Assert.Throws<ArgumentNullException>(() => linkage.IsExtern(null!));
    }

    [Fact]
    public void DeclaredNamesAreFoundInTheirOwnSets()
    {
        var linkage = new ModuleLinkage();
        linkage.DeclarePublic("OUT", FirstLocation);
        linkage.DeclareExtern("IN", FirstLocation);

        Assert.True(linkage.IsPublic("OUT"));
        Assert.False(linkage.IsPublic("IN"));
        Assert.True(linkage.IsExtern("IN"));
        Assert.False(linkage.IsExtern("OUT"));
        Assert.False(linkage.IsPublic(string.Empty));
        Assert.False(linkage.IsExtern("   "));
        Assert.Equal(1, linkage.PublicCount);
        Assert.Equal(1, linkage.ExternCount);
    }

    [Fact]
    public void RepeatDeclarationKeepsTheFirstPosition()
    {
        var linkage = new ModuleLinkage();
        linkage.DeclarePublic("OUT", FirstLocation);
        linkage.DeclarePublic("OUT", SecondLocation);
        linkage.DeclareExtern("IN", FirstLocation);
        linkage.DeclareExtern("IN", SecondLocation);

        Assert.Equal(1, linkage.PublicCount);
        Assert.Equal(1, linkage.ExternCount);
        Assert.Equal(FirstLocation, Assert.Single(linkage.GetPublicDeclarations()).Location);
        Assert.Equal(FirstLocation, Assert.Single(linkage.GetExternDeclarations()).Location);
    }

    [Fact]
    public void CaseSensitiveNamesAreDistinct()
    {
        var linkage = new ModuleLinkage();
        linkage.DeclarePublic("OUT", null);
        linkage.DeclarePublic("out", null);

        Assert.Equal(2, linkage.PublicCount);
        Assert.True(linkage.IsPublic("OUT"));
        Assert.True(linkage.IsPublic("out"));
    }

    [Fact]
    public void SnapshotsAreSortedByName()
    {
        var linkage = new ModuleLinkage();
        linkage.DeclarePublic("ZEBRA", null);
        linkage.DeclarePublic("apple", null);
        linkage.DeclareExtern("Mango", null);
        linkage.DeclareExtern("CHERRY", null);

        var publics = linkage.GetPublicDeclarations();
        Assert.Equal(2, publics.Count);
        Assert.Equal("ZEBRA", publics[0].Name);
        Assert.Equal("apple", publics[1].Name);

        var externs = linkage.GetExternDeclarations();
        Assert.Equal(2, externs.Count);
        Assert.Equal("CHERRY", externs[0].Name);
        Assert.Equal("Mango", externs[1].Name);
    }

    [Fact]
    public void EmptyLinkageSnapshotsAreEmpty()
    {
        var linkage = new ModuleLinkage();

        Assert.Empty(linkage.GetPublicDeclarations());
        Assert.Empty(linkage.GetExternDeclarations());
        Assert.Equal(0, linkage.PublicCount);
        Assert.Equal(0, linkage.ExternCount);
    }
}
