using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using OhmKitten.Library.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class CompositionAdaptersTests
{
    [Fact]
    public void SessionOptionsMapper_maps_assemble_options_and_link_options()
    {
        var assembleOptions = new AssembleOptions
        {
            Cpu = CpuId.Z80,
            AllowMultiStatement = true,
            MultiplicativePrecedence = true,
            ListInPass1 = true,
            NoResponsePolicy = InteractiveNoResponsePolicy.ThrowException
        };

        var config = SessionOptionsMapper.ToSessionConfiguration(assembleOptions);

        Assert.Equal("z80", config.CpuId);
        Assert.True(config.Switches.IsEnabled(SessionSwitchId.AllowMultiStatement));
        Assert.True(config.Switches.IsEnabled(SessionSwitchId.MultiplicativePrecedence));
        Assert.True(config.Switches.IsEnabled(SessionSwitchId.ListInPass1));
        Assert.Equal(InteractiveNoResponseMode.ThrowException, config.NoResponseMode);
        Assert.Equal(65001, config.SourceEncodingCodePage);
        Assert.Equal(932, config.StringLiteralEncodingCodePage);

        var linkOptions = new LinkOptions(
            LinkMode.SingleOrgBase,
            firstSourceName: "main.asm",
            concatenationOrder: ["sub.asm"]);
        var linkRequest = SessionOptionsMapper.ToLinkRequest(linkOptions);

        Assert.Equal(LinkPlacementMode.SingleOrgBase, linkRequest.Mode);
        Assert.Equal("main.asm", linkRequest.FirstSourceName);
        Assert.Equal(["sub.asm"], linkRequest.ConcatenationOrder);
    }

    [Fact]
    public void SyntaxFixupExpressionEvaluator_evaluates_compound_expressions_in_linker()
    {
        var services = new ServiceCollection();
        services.AddOhmComposition();
        var provider = services.BuildServiceProvider();

        var evaluator = provider.GetRequiredService<IFixupExpressionEvaluator>();
        var symbols = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["BASE"] = 0x3000,
            ["OFF"] = 0x10
        };

        Assert.True(evaluator.TryEvaluate("BASE + OFF * 2", symbols, out var val));
        Assert.Equal(0x3020, val);

        Assert.True(evaluator.TryEvaluate("BASE", symbols, out var exact));
        Assert.Equal(0x3000, exact);

        Assert.False(evaluator.TryEvaluate("UNKNOWN + 1", symbols, out _));
    }

    [Fact]
    public void ObjectIOSourceObjectCodec_wires_librarian_roundtrip_end_to_end()
    {
        var services = new ServiceCollection();
        services.AddOhmComposition();
        var provider = services.BuildServiceProvider();

        var librarian = provider.GetRequiredService<ILibrarian>();
        var libraryFormat = provider.GetRequiredService<ILibraryFormat>();

        var obj = new SourceObject(
            new SourceObjectMetadata("z80", "ohm-z80", "1.0", "1.0.0", AssemblySessionConfiguration.DefaultCredits),
            [new Segment(new SegmentId("seg1"), SegmentPlacement.AtAddress(new Address(0x4000)), new byte[] { 0xAF, 0xC9 })],
            publicSymbols: [new PublicSymbol("CLEAR_A", new SymbolValue.InSegment(new SegmentPosition(new SegmentId("seg1"), 0)))]);

        var createResult = librarian.Create([new LibraryModule("clear.obj", obj)]);
        Assert.True(createResult.IsSuccess);

        var archiveBytes = libraryFormat.Write(createResult.Value!);
        var openResult = librarian.Open(archiveBytes);
        Assert.True(openResult.IsSuccess);

        var selected = librarian.Select(openResult.Value!, ["CLEAR_A"]);
        Assert.True(selected.IsSuccess);
        Assert.Single(selected.Value!);
        Assert.Equal("clear.obj", selected.Value![0].ModuleName);
        Assert.Equal(new byte[] { 0xAF, 0xC9 }, selected.Value![0].SourceObject.Segments[0].CopyBytes());
    }
}
