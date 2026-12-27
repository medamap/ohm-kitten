using OhmKitten.AssemblerCore.Domain;
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.ObjectIO.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class NamespaceTests
{
    private static OhmAssembler Create() =>
        OhmAssembler.Create(b => b.AddCpuPack(SessionZ80TestPackFixture.BuildZ80Pack()));

    private static ResolvedCpuPack BuildShippedZ80Pack()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var path = Path.Combine(directory.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(path))
            {
                var services = new ServiceCollection();
                services.AddCpuAbstraction();
                using var provider = services.BuildServiceProvider();
                var reader = provider.GetRequiredService<ICpuPackJsonReader>();
                var loader = provider.GetRequiredService<ICpuPackLoader>();
                var pack = reader.Read(File.ReadAllText(path));
                var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());
                Assert.True(resolved.Success, string.Join(" | ", resolved.Diagnostics.Select(diagnostic => diagnostic.Message)));
                return resolved.Resolved!;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Could not find packs/z80/z80.pack.json.");
    }

    [Fact]
    public void ForwardReferenceAcrossNamespacesUsesFinalAddressAfterObjectRoundTrip()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject("""
                NAMESPACE CODE
                JP target
                DW target+1
                NAMESPACE DATA
            target: DB 42
            """);
        Assert.True(obj.IsSuccess);
        var services = new ServiceCollection();
        services.AddOhmComposition([SessionZ80TestPackFixture.BuildZ80Pack()]);
        using var provider = services.BuildServiceProvider();
        var format = provider.GetRequiredService<ISourceObjectFormat>();
        var decoded = format.Read(format.Write(obj.Value));
        Assert.True(decoded.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", decoded.Value)],
            new LinkOptions(LinkMode.RespectAllOrg)
            {
                NamespacePlacements = [new NamespacePlacement("DATA", new Address(0x1231), 16)]
            });
        Assert.True(linked.IsSuccess);
        Assert.Equal(0x1240L, linked.Value.Symbols["DATA::target"]);
        Assert.Equal(new byte[] { 0xC3, 0x40, 0x12, 0x41, 0x12 }, linked.Value.Images[0].CopyBytes());
        Assert.Equal(new byte[] { 42 }, linked.Value.Images[1].CopyBytes());
    }

    [Fact]
    public void LaterDefinitionMakesUnqualifiedReferenceAmbiguous()
    {
        using var asm = Create();
        var result = asm.Assemble("""
                NAMESPACE ONE
            item: DW item
                NAMESPACE TWO
            item: DB 1
            """);
        Assert.Contains(result.Diagnostics, d =>
            d.Message == "Ambiguous operand 'item'. Qualify it as <namespace>::item.");
    }

    [Fact]
    public void StrictRequiresQualificationEvenWithinOneFile()
    {
        using var asm = Create();
        var strict = new AssembleOptions { StrictNamespaces = true };
        var bad = asm.Assemble(" NAMESPACE CODE\nstart: DW start", options: strict);
        Assert.Contains(bad.Diagnostics, d => d.Message.Contains("Unknown Operand Namespace"));
        var good = asm.Assemble(" ORG 256\nCODE::start: DW CODE::start", options: strict);
        Assert.True(good.Success);
        Assert.Equal(new byte[] { 0, 1 }, good.Image.ToArray());
    }

    [Fact]
    public void IncludedFileRequiresQualification()
    {
        using var asm = Create();
        var sources = new Dictionary<string, string>
        {
            ["main"] = " NAMESPACE CODE\n DW value\n $INCLUDE data.inc",
            ["data.inc"] = " NAMESPACE DATA\nvalue: DB 5"
        };
        var result = asm.Assemble(sources, "main");
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("Unknown Operand Namespace"));
        sources["main"] = sources["main"].Replace("DW value", "DW DATA::value");
        Assert.Equal(new byte[] { 2, 0, 5 }, asm.Assemble(sources, "main").Image.ToArray());
    }

    [Fact]
    public void QualifiedImportsAndRepeatedFragmentsLinkInOrder()
    {
        using var asm = Create();
        var first = asm.AssembleToObject(" NAMESPACE CODE\n DW CODE::dest", "first");
        var second = asm.AssembleToObject(" NAMESPACE CODE\ndest: DB 9", "second");
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        var linked = asm.Link([new NamedSourceObject("first", first.Value), new NamedSourceObject("second", second.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x1000), 256)]
            });
        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 2, 16, 9 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" NAMESPACE WORK\n")]
    public void AliasDistancesAndAddressesUseTheLabelPosition(string prefix)
    {
        using var asm = Create();
        var result = asm.Assemble(prefix + """
             ORG 0x8000
            FIXED: DB 7,8
            TARGET: NOP
            ALIAS EQU TARGET
            A2 EQU ALIAS+2
            DIST EQU ALIAS-FIXED
            NEXTDIST EQU A2-FIXED
             DW DIST,ALIAS-FIXED,NEXTDIST,A2-FIXED,ALIAS
             DB DIST
             LD A,NEXTDIST
             DS ALIAS-FIXED
            """);
        Assert.True(result.Success, string.Join(" | ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 7, 8, 0, 2, 0, 2, 0, 4, 0, 4, 0, 2, 0x80, 2, 0x3e, 4, 0, 0 }, result.Image.ToArray());
    }

    [Fact]
    public void RebasedFixedLabelAndAliasKeepTheirDistance()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\n ORG 0x8000\nBASE: NOP\nTARGET: NOP\nALIAS EQU TARGET\n DW ALIAS-BASE,ALIAS");
        Assert.True(obj.IsSuccess);
        var linked = asm.Link([new NamedSourceObject("main", obj.Value)], new LinkOptions(LinkMode.IgnoreSingleOrg));
        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0, 0, 1, 0, 1, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void ForwardAliasAddressIsAvailableToConditionalAssembly()
    {
        using var asm = Create();
        var result = asm.Assemble("""
             NAMESPACE WORK
             ORG 0x8000
            BASE: DB 7,8
            ALIAS EQU TARGET
            TARGET: NOP
             $IF WORK::ALIAS=32770
             DB 41
             $ELSE
             DB 42
             $ENDIF
            """);
        Assert.True(result.Success, string.Join(" | ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 7, 8, 0, 41 }, result.Image.ToArray());
    }

    [Fact]
    public void RelocatableAliasDistanceAllocatesSpace()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\nBASE: DB 7,8\nTARGET: NOP\nALIAS EQU TARGET\nDIST EQU ALIAS-BASE\n DS DIST\n DW ALIAS-BASE");
        Assert.True(obj.IsSuccess);
        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("WORK", new Address(0x8000))]
            });
        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 7, 8, 0, 0, 0, 2, 0 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Theory]
    [InlineData(" $IF WORK::ALIAS\n $ENDIF")]
    [InlineData(" DS ALIAS-BASE")]
    [InlineData("DIST EQU ALIAS-BASE")]
    public void UnknownAliasDistanceRequiresDiagnostic(string use)
    {
        using var asm = Create();
        var result = asm.Assemble(" NAMESPACE WORK\nBASE: NOP\n NAMESPACE WORK\nTARGET: NOP\nALIAS EQU TARGET\n" + use);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("relocat"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" NAMESPACE WORK\n")]
    public void FixedCurrentLocationEquEmitsDistance(string prefix)
    {
        using var asm = Create();
        var result = asm.Assemble(prefix + " ORG 0x8000\nSTART: DB 7,8,9\nSIZE EQU $-START\n DB SIZE");
        Assert.True(result.Success);
        Assert.Equal(new byte[] { 7, 8, 9, 3 }, result.Image.ToArray());
    }

    [Fact]
    public void FixedCurrentLocationEquSubtractsLabelFromEarlierOrg()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\n ORG 0x8000\nSTART: NOP\n ORG 0x8010\n NOP\nSIZE EQU $-START\n PUBLIC SIZE\n DB SIZE");
        Assert.True(obj.IsSuccess);
        var size = Assert.Single(obj.Value.PublicSymbols, symbol => symbol.Name == "WORK::SIZE");
        Assert.Equal(17L, Assert.IsType<SymbolValue.Absolute>(size.Value).Value);
    }

    [Fact]
    public void FixedNamespaceCurrentLocationEquExportsAbsoluteAddress()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\n ORG 0x8000\n NOP\nPTR EQU $+0x100\n PUBLIC PTR");
        Assert.True(obj.IsSuccess);
        var ptr = Assert.Single(obj.Value.PublicSymbols, symbol => symbol.Name == "WORK::PTR");
        Assert.Equal(0x8101L, Assert.IsType<SymbolValue.Absolute>(ptr.Value).Value);
    }

    [Fact]
    public void FixedCurrentLocationWordEmitsAddress()
    {
        using var asm = Create();
        var result = asm.Assemble(" ORG 0x8000\n NOP\n DW $");
        Assert.True(result.Success);
        Assert.Equal(new byte[] { 0, 1, 0x80 }, result.Image.ToArray());
    }

    [Theory]
    [InlineData(" DW $")]
    [InlineData("PTR EQU $\n DW PTR")]
    public void RelocatableCurrentLocationWordUsesMarker(string source)
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\n NOP\n" + source);
        Assert.True(obj.IsSuccess);
        var fixup = Assert.Single(obj.Value.Fixups);
        if (source.Contains("EQU"))
        {
            var ptr = Assert.Single(obj.Value.PublicSymbols, symbol => symbol.Name == "WORK::PTR");
            Assert.Equal(1, Assert.IsType<SymbolValue.InSegment>(ptr.Value).Position.Offset);
        }
        else
        {
            Assert.Contains("..__LLOC_", fixup.ExpressionText);
        }
        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("WORK", new Address(0x8000))]
            });
        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0, 1, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void FixedNamespaceEquExportsAbsoluteAddressBeyondSegment()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\n ORG 0x8000\nFIXED: NOP\nPTR EQU FIXED+0x100\n PUBLIC PTR");
        Assert.True(obj.IsSuccess);
        var ptr = Assert.Single(obj.Value.PublicSymbols, symbol => symbol.Name == "WORK::PTR");
        Assert.Equal(0x8100L, Assert.IsType<SymbolValue.Absolute>(ptr.Value).Value);
    }

    [Fact]
    public void FixedNamespaceEquEmitsAddressBeyondSegment()
    {
        using var asm = Create();
        var result = asm.Assemble(" NAMESPACE WORK\n ORG 0x8000\nFIXED: NOP\nPTR EQU FIXED+0x100\n DW PTR");
        Assert.True(result.Success);
        Assert.Equal(new byte[] { 0, 0, 0x81 }, result.Image.ToArray());
    }

    [Fact]
    public void RelocatableNamespaceEquPreservesEndPosition()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE WORK\nitem: NOP\nPTR EQU item+1");
        Assert.True(obj.IsSuccess);
        var ptr = Assert.Single(obj.Value.PublicSymbols, symbol => symbol.Name == "WORK::PTR");
        Assert.Equal(1, Assert.IsType<SymbolValue.InSegment>(ptr.Value).Position.Offset);
    }

    [Fact]
    public void RelocatableNamespaceEquBeyondSegmentReportsDiagnostic()
    {
        using var asm = Create();
        var obj = asm.Assemble(" NAMESPACE WORK\nitem: NOP\nPTR EQU item+256");
        Assert.False(obj.Success);
        Assert.Contains(obj.Diagnostics, d => d.Message.Contains("WORK::PTR"));
    }

    [Fact]
    public void ExternalNamespaceEquKeepsLinkerReference()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" EXTRN remote\n NAMESPACE WORK\nPTR EQU remote+1\n DW PTR");
        Assert.True(obj.IsSuccess);
        Assert.Contains("remote", Assert.Single(obj.Value.Fixups).ExpressionText);
        Assert.Single(Assert.Single(obj.Value.ExternalReferences).UseSites);
        var definition = asm.AssembleToObject(" ORG 0x9000\n PUBLIC remote\nremote: NOP");
        Assert.True(definition.IsSuccess);
        var linked = asm.Link([new NamedSourceObject("main", obj.Value), new NamedSourceObject("lib", definition.Value)],
            new LinkOptions(LinkMode.RespectAllOrg)
            {
                NamespacePlacements = [new NamespacePlacement("WORK", new Address(0x8000))]
            });
        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 1, 0x90 }, linked.Value.Images.Single(i => i.StartAddress.Value == 0x8000).CopyBytes());
    }

    [Fact]
    public void NamespaceEquAliasRemainsRelocatableAfterLinking()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject("""
                NAMESPACE CODE
            target: NOP
            alias EQU target
                DW alias
            """);
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void NamespaceEquAliasCanBeImportedAfterObjectRoundTrip()
    {
        using var asm = Create();
        var definition = asm.AssembleToObject(" NAMESPACE CODE\ntarget: NOP\nalias EQU target");
        var reference = asm.AssembleToObject(" NAMESPACE CODE\n DW CODE::alias");
        Assert.True(definition.IsSuccess);
        Assert.True(reference.IsSuccess);

        var services = new ServiceCollection();
        services.AddOhmComposition([SessionZ80TestPackFixture.BuildZ80Pack()]);
        using var provider = services.BuildServiceProvider();
        var format = provider.GetRequiredService<ISourceObjectFormat>();
        var decodedDefinition = format.Read(format.Write(definition.Value));
        var decodedReference = format.Read(format.Write(reference.Value));
        Assert.True(decodedDefinition.IsSuccess);
        Assert.True(decodedReference.IsSuccess);

        var objects = new[]
        {
            new NamedSourceObject("definition", decodedDefinition.Value),
            new NamedSourceObject("reference", decodedReference.Value)
        };
        var linked = asm.Link(objects, new LinkOptions(LinkMode.IgnoreSingleOrg)
        {
            NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
        });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void AbsoluteNamespaceEquUsedAsBitIndexDoesNotCreateRelocation()
    {
        using var asm = OhmAssembler.Create(builder => builder.AddCpuPack(BuildShippedZ80Pack()));
        var result = asm.Assemble(" NAMESPACE CODE\nINDEX EQU 1\nBIT INDEX,B");

        Assert.True(result.Success, string.Join(" | ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal(new byte[] { 0xCB, 0x48 }, result.Image.ToArray());
    }

    [Fact]
    public void ForwardNamespaceEquAliasKeepsPassValuesStable()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE CODE\n DW alias\nalias EQU target\ntarget: NOP");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x02, 0x80, 0x00 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void ReopeningNamespaceStartsANewSegmentForEquDifferences()
    {
        using var asm = Create();
        var result = asm.Assemble("""
                NAMESPACE DATA
            start: DB 7
                NAMESPACE DATA
            finish: DB 8
            span EQU finish-start
            """);

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d =>
            d.Message == "A namespace EQU must resolve to one relocatable label plus an absolute value.");
    }

    [Fact]
    public void NamespaceLabelDistanceEquAllocatesDsSpace()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE DATA\nstart: DB 7\nfinish: DB 8\nspan EQU finish-start\nDS span");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("DATA", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 7, 8, 0 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void ForwardEquAliasKeepsFixedAddressWhenLinkerIgnoresOrg()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject("""
                ORG 0x8000
            DATA::alias EQU DATA::target
                DW DATA::alias
                DW DATA::target
            DATA::target: DB 7
            """);
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg));
        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 4, 0x80, 4, 0, 7 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void FixedOrgLocationAndLabelGiveAbsoluteDistance()
    {
        using var asm = Create();
        var result = asm.Assemble("""
                NAMESPACE DATA
                ORG 0x8000
            start: DB 7
            span EQU $-DATA::start
                DW span
            """);

        Assert.True(result.Success, string.Join(" | ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 7, 1, 0 }, result.Image.ToArray());
    }

    [Fact]
    public void AbsoluteOrgEquCanAddRelocatableLabelBeforeItsDefinition()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE DATA\ntarget: DS 4\n NAMESPACE CODE\n ORG 1\n DW address\naddress EQU $+DATA::target");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.RespectAllOrg)
            {
                NamespacePlacements = [new NamespacePlacement("DATA", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x03, 0x80 }, linked.Value.Images.Single(image => image.StartAddress.Value == 1).CopyBytes());
    }

    [Fact]
    public void CurrentLocationEquCanBeAliasedAgain()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE CODE\nDB 0\ncurrent EQU $\nalias EQU current\nDW alias");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x01, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void CurrentLocationInNamespaceUsesFinalLinkAddress()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE CODE\n DW $");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void CurrentLocationAddendInParenthesesUsesFinalLinkAddress()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject(" NAMESPACE CODE\n DW $+1");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x01, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void StructuredAbsoluteBranchToHiddenLabelUsesFinalLinkAddress()
    {
        using var asm = OhmAssembler.Create(builder => builder.AddCpuPack(BuildShippedZ80Pack()));
        var obj = asm.AssembleToObject(" NAMESPACE CODE\n$JP\nIF A=1 THEN NOP");
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0xFE, 0x01, 0xC2, 0x06, 0x80, 0x00 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void RelativeBranchFromNamespaceToAbsoluteLabelUsesFinalSourceAddress()
    {
        using var asm = OhmAssembler.Create(builder => builder.AddCpuPack(BuildShippedZ80Pack()));
        var source = """
                 ORG 0x1000
            fixed: NOP
                 NAMESPACE CODE
                 JR fixed
            """;
        var assembly = asm.Assemble(source);
        Assert.True(assembly.Success, string.Join(" | ", assembly.Diagnostics.Select(diagnostic => diagnostic.Message)));

        var linked = asm.Link([new NamedSourceObject("main", assembly.SourceObject!)],
            new LinkOptions(LinkMode.RespectAllOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x1001))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x00, 0x18, 0xFD }, linked.Value.Images.SelectMany(image => image.CopyBytes()));
    }

    [Fact]
    public void NamespaceRelocationFixupInlinesPrivateAbsoluteConstants()
    {
        using var asm = Create();
        var obj = asm.AssembleToObject("""
            COUNT EQU 2
                NAMESPACE CODE
            start: DW start+COUNT
            """);
        Assert.True(obj.IsSuccess);

        var linked = asm.Link([new NamedSourceObject("main", obj.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements = [new NamespacePlacement("CODE", new Address(0x8000))]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x02, 0x80 }, Assert.Single(linked.Value.Images).CopyBytes());
    }

    [Fact]
    public void ExternalNamespaceReferenceInlinesPrivateConstantAddend()
    {
        using var asm = Create();
        var data = asm.AssembleToObject(" NAMESPACE DATA\nitem: DB 0");
        var code = asm.AssembleToObject("COUNT EQU 2\n NAMESPACE CODE\n DW DATA::item+COUNT");
        Assert.True(data.IsSuccess);
        Assert.True(code.IsSuccess);

        var linked = asm.Link(
            [new NamedSourceObject("data", data.Value), new NamedSourceObject("code", code.Value)],
            new LinkOptions(LinkMode.IgnoreSingleOrg)
            {
                NamespacePlacements =
                [
                    new NamespacePlacement("CODE", new Address(0x8000)),
                    new NamespacePlacement("DATA", new Address(0x9000))
                ]
            });

        Assert.True(linked.IsSuccess);
        Assert.Equal(new byte[] { 0x02, 0x90 }, linked.Value.Images.Single(image => image.StartAddress.Value == 0x8000).CopyBytes());
    }

    [Theory]
    [InlineData(" NAMESPACE")]
    [InlineData(" NAMESPACE 12")]
    [InlineData(" NAMESPACE A,B")]
    public void InvalidDeclarationsFail(string source)
    {
        using var asm = Create();
        Assert.False(asm.Assemble(source).Success);
    }
}
