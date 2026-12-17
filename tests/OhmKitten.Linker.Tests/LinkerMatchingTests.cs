using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerMatchingTests
{
    [Fact]
    public void ExternMatchesPublicAcrossObjects()
    {
        var linker = LinkFixtures.DefaultLinker();
        var caller = LinkFixtures.Named("caller", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00, 0x00) },
            externs: new[] { LinkFixtures.Extern("TARGET", LinkFixtures.At("code", 1)) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 1, "TARGET") }));
        var callee = LinkFixtures.Named("callee", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x200, 0xC9) },
            publics: new[] { LinkFixtures.PublicAt("TARGET", "code", 0) }));

        var result = linker.Link(
            new[] { caller, callee },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        var images = result.Value.Images;
        Assert.Equal(2, images.Count);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x02 }, images[0].CopyBytes());
        Assert.Equal(new byte[] { 0xC9 }, images[1].CopyBytes());
        Assert.Equal(0x200, result.Value.Symbols["TARGET"]);
    }

    [Fact]
    public void ExternMatchesGroupEntry()
    {
        var linker = LinkFixtures.DefaultLinker();
        var caller = LinkFixtures.Named("caller", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            externs: new[] { LinkFixtures.Extern("FUNC1", LinkFixtures.At("code", 0)) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 0, "FUNC1") }));
        var callee = LinkFixtures.Named("callee", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("code", "FUNCTION", "FUNC1", 16, 0xC9),
        }));

        var result = linker.Link(
            new[] { caller, callee },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x10, 0x01 }, result.Value.Images[0].CopyBytes());
        Assert.Equal(0x110, result.Value.Symbols["FUNC1"]);
    }

    [Fact]
    public void UnresolvedExternFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var caller = LinkFixtures.Named("caller", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            externs: new[] { LinkFixtures.Extern("MISSING", LinkFixtures.At("code", 0)) }));

        var result = linker.Link(
            new[] { caller },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_UNRESOLVED_EXTRN", result.Error.Code);
    }

    [Fact]
    public void UnusedExternMustStillResolve()
    {
        var linker = LinkFixtures.DefaultLinker();
        var caller = LinkFixtures.Named("caller", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            externs: new[] { LinkFixtures.Extern("MISSING") }));

        var result = linker.Link(
            new[] { caller },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_UNRESOLVED_EXTRN", result.Error.Code);
    }

    [Fact]
    public void DuplicatePublicFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("DUP", "code", 0) }));
        var second = LinkFixtures.Named("second", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x200, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("DUP", "code", 0) }));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_DUPLICATE_PUBLIC", result.Error.Code);
    }

    [Fact]
    public void EntryLabelCollidingWithPublicFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("NAME", "code", 0) }));
        var second = LinkFixtures.Named("second", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("code", "G", "NAME", 1, 0x00),
        }));

        var result = linker.Link(
            new[] { first, second },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_DUPLICATE_PUBLIC", result.Error.Code);
    }

    [Fact]
    public void DuplicateEntryLabelsFail()
    {
        var linker = LinkFixtures.DefaultLinker();
        var first = LinkFixtures.Named("first", LinkFixtures.Object(new[]
        {
            LinkFixtures.RelocSegment("a", "G", "E", 1, 0x00),
            LinkFixtures.RelocSegment("b", "G", "E", 1, 0x01),
        }));

        var result = linker.Link(
            new[] { first },
            LinkFixtures.Request(LinkPlacementMode.IgnoreSingleOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_DUPLICATE_PUBLIC", result.Error.Code);
    }

    [Fact]
    public void MatchingIsCaseSensitive()
    {
        var linker = LinkFixtures.DefaultLinker();
        var caller = LinkFixtures.Named("caller", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            externs: new[] { LinkFixtures.Extern("target", LinkFixtures.At("code", 0)) }));
        var callee = LinkFixtures.Named("callee", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x200, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("TARGET", "code", 0) }));

        var result = linker.Link(
            new[] { caller, callee },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_UNRESOLVED_EXTRN", result.Error.Code);
    }

    [Fact]
    public void FixupWithoutExternRecordStillResolves()
    {
        var linker = LinkFixtures.DefaultLinker();
        var caller = LinkFixtures.Named("caller", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 0, "TARGET") }));
        var callee = LinkFixtures.Named("callee", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x200, 0xC9) },
            publics: new[] { LinkFixtures.PublicAt("TARGET", "code", 0) }));

        var result = linker.Link(
            new[] { caller, callee },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x02 }, result.Value.Images[0].CopyBytes());
    }

    [Fact]
    public void AbsolutePublicsJoinTheSymbolTable()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            publics: new[] { LinkFixtures.PublicAbs("CONST", 0x2A) },
            fixups: new[] { LinkFixtures.Abs8Fixup("code", 0, "CONST") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x2A, 0x00 }, result.Value.Images[0].CopyBytes());
        Assert.Equal(0x2A, result.Value.Symbols["CONST"]);
    }

    [Fact]
    public void InSegmentPublicAtEndOffsetResolves()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("END", "code", 1) });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(0x101, result.Value.Symbols["END"]);
    }
}
