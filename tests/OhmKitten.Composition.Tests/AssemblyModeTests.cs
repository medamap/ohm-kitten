using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class AssemblyModeTests
{
    private static OhmAssembler Create() =>
        OhmAssembler.Create(b => b.AddCpuPack(SessionZ80TestPackFixture.BuildZ80Pack()));

    private static SourceObject RoundTrip(SourceObject obj)
    {
        var services = new ServiceCollection();
        services.AddOhmComposition([SessionZ80TestPackFixture.BuildZ80Pack()]);
        using var provider = services.BuildServiceProvider();
        var format = provider.GetRequiredService<ISourceObjectFormat>();
        return format.Read(format.Write(obj)).Value;
    }

    [Theory]
    [InlineData(" $MODERN\n", AssemblyMode.Traditional, AssemblyMode.Modern)]
    [InlineData(" $TRADITIONAL\n", AssemblyMode.Modern, AssemblyMode.Traditional)]
    [InlineData("", AssemblyMode.Modern, AssemblyMode.Modern)]
    public void EffectiveModeSurvivesSerialization(string directive, AssemblyMode configured, AssemblyMode expected)
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(directive + " ORG 0\n NOP", options: new AssembleOptions { Mode = configured });
        Assert.Equal(expected, RoundTrip(obj.Value).Mode);
    }

    [Fact]
    public void ConflictingSourceDirectivesFail()
    {
        using var asm = Create();
        var result = asm.Assemble(" $MODERN\n $TRADITIONAL\n ORG 0\n NOP");
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("cannot be combined"));
    }

    [Theory]
    [InlineData("target+1", "LINK_SEGMENT_POSITION")]
    [InlineData("target-local", "LINK_SEGMENT_DISTANCE")]
    public void ConsumerControlsMixedLinkAndForceIsTemporary(string expression, string code)
    {
        using var asm = Create();
        var provider = asm.AssembleToObject(" NAMESPACE DATA\ntarget: DB 1").Value;
        Assert.Equal(AssemblyMode.Traditional, provider.Mode);
        var source = $" EXTRN DATA::target\n NAMESPACE CODE\nlocal: DW DATA::{expression}";
        var modern = RoundTrip(asm.AssembleToObject(source, options: new AssembleOptions { Mode = AssemblyMode.Modern }).Value);
        var normal = new LinkOptions(LinkMode.RespectAllOrg);
        NamedSourceObject[] Inputs(SourceObject consumer) => [new("consumer", consumer), new("provider", provider)];
        var inputs = Inputs(modern);
        Assert.Equal(code, asm.Link(inputs, normal).Error.Code);
        Assert.True(asm.Link(inputs, new LinkOptions(LinkMode.RespectAllOrg) { ForceTraditional = true }).IsSuccess);
        Assert.Equal(code, asm.Link(inputs, normal).Error.Code);
        Assert.True(asm.Link(Inputs(asm.AssembleToObject(source).Value), normal).IsSuccess);
    }

    [Theory]
    [InlineData(" NAMESPACE DATA\n ORG 100\nitem: NOP\nptr EQU item+256")]
    [InlineData(" NAMESPACE DATA\nitem: NOP\nptr EQU item+1")]
    public void PublicPositionCheckedOnlyAtLink(string source)
    {
        using var asm = Create();
        var obj = RoundTrip(asm.AssembleToObject(source, options: new AssembleOptions { Mode = AssemblyMode.Modern }).Value);
        NamedSourceObject[] inputs = [new("data", obj)];
        Assert.Equal("LINK_SEGMENT_POSITION", asm.Link(inputs, new LinkOptions(LinkMode.RespectAllOrg)).Error.Code);
        Assert.True(asm.Link(inputs, new LinkOptions(LinkMode.RespectAllOrg) { ForceTraditional = true }).IsSuccess);
    }

    [Fact]
    public void SameSegmentDistanceAndUnusedFormulaAreLegal()
    {
        using var asm = Create();
        var result = asm.Assemble(" $MODERN\n ORG 0\nunused EQU 90000\n NAMESPACE DATA\nfirst: DB 0\nlast: DW last-first");
        Assert.True(result.Success);
    }

    [Theory]
    [InlineData(" ORG 0\nfirst: NOP\n ORG 16\nlast: DW last-first", "LINK_SEGMENT_DISTANCE")]
    [InlineData(" ORG 0\nfirst: NOP\n ORG 16\nlast: NOP\nspan EQU last-first\n DW span", "LINK_SEGMENT_DISTANCE")]
    [InlineData(" ORG 0\nfirst: NOP\nptr EQU first+2\n PUBLIC ptr", "LINK_SEGMENT_POSITION")]
    public void FoldedExpressionsRetainSegmentCoordinates(string source, string error)
    {
        using var asm = Create();
        var obj = RoundTrip(asm.AssembleToObject(source, options: new AssembleOptions { Mode = AssemblyMode.Modern }).Value);
        NamedSourceObject[] inputs = [new("fixed", obj)];
        Assert.Equal(error, asm.Link(inputs, new LinkOptions(LinkMode.RespectAllOrg)).Error.Code);
        Assert.True(asm.Link(inputs, new LinkOptions(LinkMode.RespectAllOrg) { ForceTraditional = true }).IsSuccess);
    }

    [Fact]
    public void ModernProviderDoesNotTightenTraditionalConsumer()
    {
        using var asm = Create();
        var provider = asm.AssembleToObject(" $MODERN\n NAMESPACE DATA\ntarget: DB 1").Value;
        var consumer = asm.AssembleToObject(" EXTRN DATA::target\n NAMESPACE CODE\n DW DATA::target+9").Value;
        NamedSourceObject[] inputs = [new("consumer", consumer), new("provider", provider)];
        Assert.True(asm.Link(inputs, new LinkOptions(LinkMode.RespectAllOrg)).IsSuccess);
    }

    [Fact]
    public void UnrepresentableNamespaceExportIsDeferred()
    {
        using var asm = Create();
        var obj = RoundTrip(asm.AssembleToObject(" $MODERN\n NAMESPACE DATA\nitem: NOP\nptr EQU item+256").Value);
        var result = asm.Link([new NamedSourceObject("data", obj)], new LinkOptions(LinkMode.RespectAllOrg));
        Assert.Equal("LINK_SEGMENT_POSITION", result.Error.Code);
    }
}
