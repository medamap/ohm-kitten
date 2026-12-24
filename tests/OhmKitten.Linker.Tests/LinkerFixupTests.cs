using OhmKitten.Linker.Domain;
using Xunit;

namespace OhmKitten.Linker.Tests;

public sealed class LinkerFixupTests
{
    [Fact]
    public void Absolute8PatchesOneByte()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0xFF) },
            publics: new[] { LinkFixtures.PublicAbs("V", 0x7F) },
            fixups: new[] { LinkFixtures.Abs8Fixup("code", 0, "V") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x7F, 0xFF }, result.Value.Images[0].CopyBytes());
    }

    [Fact]
    public void Absolute8RejectsOutOfRange()
    {
        foreach (var value in new long[] { -1, 256 })
        {
            var linker = LinkFixtures.DefaultLinker();
            var objects = LinkFixtures.Object(
                new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
                publics: new[] { LinkFixtures.PublicAbs("V", value) },
                fixups: new[] { LinkFixtures.Abs8Fixup("code", 0, "V") });

            var result = linker.Link(
                new[] { LinkFixtures.Named("only", objects) },
                LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

            Assert.True(result.IsFailure);
            Assert.Equal("LINK_FIXUP_RANGE", result.Error.Code);
        }
    }

    [Fact]
    public void Absolute16RejectsOutOfRange()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            publics: new[] { LinkFixtures.PublicAbs("V", 0x1_0000) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 0, "V") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_FIXUP_RANGE", result.Error.Code);
    }

    [Fact]
    public void LegacyCurrentLocationMarkerWithSuffixUsesSourceSegment()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 0, "..__LLOC_0_1") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x01 }, result.Value.Images[0].CopyBytes());
    }

    [Fact]
    public void RelativeForwardPatchesDistance()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00, 0x00, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("TARGET", "code", 3) },
            fixups: new[] { LinkFixtures.RelFixup("code", 0, "TARGET") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x02, 0x00, 0x00, 0x00 }, result.Value.Images[0].CopyBytes());
    }

    [Fact]
    public void RelativeBackwardPatchesTwosComplement()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("TARGET", "code", 0) },
            fixups: new[] { LinkFixtures.RelFixup("code", 2, "TARGET") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x00, 0xFD }, result.Value.Images[0].CopyBytes());
    }

    [Fact]
    public void RelativeOutOfRangeFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var near = LinkFixtures.Named("near", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00) },
            fixups: new[] { LinkFixtures.RelFixup("code", 0, "FAR") }));
        var far = LinkFixtures.Named("far", LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x200, 0x00) },
            publics: new[] { LinkFixtures.PublicAt("FAR", "code", 0) }));

        var result = linker.Link(
            new[] { near, far },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_FIXUP_RANGE", result.Error.Code);
    }

    [Fact]
    public void UnresolvableExpressionFails()
    {
        var linker = LinkFixtures.DefaultLinker();
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 0, "START+1") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsFailure);
        Assert.Equal("LINK_UNRESOLVED_FIXUP", result.Error.Code);
    }

    [Fact]
    public void InjectedEvaluatorSubstitutesExpressionSemantics()
    {
        var linker = new Application.Linker(new ConstantEvaluator());
        var objects = LinkFixtures.Object(
            new[] { LinkFixtures.AbsSegment("code", 0x100, 0x00, 0x00) },
            fixups: new[] { LinkFixtures.AbsFixup("code", 0, "START+1") });

        var result = linker.Link(
            new[] { LinkFixtures.Named("only", objects) },
            LinkFixtures.Request(LinkPlacementMode.RespectAllOrg));

        Assert.True(result.IsSuccess);
        Assert.Equal(new byte[] { 0x34, 0x12 }, result.Value.Images[0].CopyBytes());
    }

    [Fact]
    public void NullEvaluatorIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new Application.Linker(null!));
    }

    private sealed class ConstantEvaluator : IFixupExpressionEvaluator
    {
        public bool TryEvaluate(string expressionText, IReadOnlyDictionary<string, long> symbols, out long value)
        {
            value = 0x1234;
            return true;
        }
    }
}
