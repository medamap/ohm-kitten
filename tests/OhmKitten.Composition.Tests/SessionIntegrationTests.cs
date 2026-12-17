using System.Text;
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.Library.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class SessionIntegrationTests
{
    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddOhmComposition([SessionZ80TestPackFixture.BuildZ80Pack()]);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Design_v1_section_1_1_pipeline_distinguishes_LD_A_0_and_LD_A_00H()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions());

        var source1 = """
                    ORG   $3000
            LABEL:  LD    A,0
                    RET
                    END
            """;
        var res1 = session.Execute(new Dictionary<string, string> { ["sample.asm"] = source1 }, "sample.asm", config);

        Assert.True(res1.Success, string.Join("; ", res1.Diagnostics.Select(d => d.Message)));
        Assert.NotNull(res1.SourceObject);
        Assert.Single(res1.SourceObject!.Segments);
        Assert.Equal(new byte[] { 0xAF, 0xC9 }, res1.SourceObject.Segments[0].CopyBytes());
        Assert.Contains(res1.Symbols, s => s.Name == "LABEL" && s.Value == 0x3000);

        var source2 = """
                    ORG   $3000
                    LD    A,00H
                    RET
                    END
            """;
        var res2 = session.Execute(new Dictionary<string, string> { ["sample2.asm"] = source2 }, "sample2.asm", config);

        Assert.True(res2.Success, string.Join("; ", res2.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0x3E, 0x00, 0xC9 }, res2.SourceObject!.Segments[0].CopyBytes());
    }

    [Fact]
    public void Two_pass_resolves_forward_references_and_pseudo_instructions_including_shift_jis_DM()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions { MultiplicativePrecedence = true });

        var source = """
BASE:   EQU   $3000
        ORG   BASE
        JP    TARGET
        DB    1 + 2 * 3
        DW    TARGET
        DM    "ｱｲ"
        DS    2
TARGET: RET
        END
""";

        var result = session.Execute(new Dictionary<string, string> { ["fwd.asm"] = source }, "fwd.asm", config);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        var bytes = result.SourceObject!.Segments[0].CopyBytes();
        // Layout:
        // $3000: JP TARGET (3 bytes: C3 0A 30)
        // $3003: DB 7      (1 byte: 07)
        // $3004: DW TARGET (2 bytes: 0A 30)
        // $3006: DM "ｱｲ"   (Shift-JIS half-width kana: B1 B2)
        // $3008: DS 2      (2 bytes: 00 00)
        // $300A: RET       (1 byte: C9)
        Assert.Equal(
            new byte[] { 0xC3, 0x0A, 0x30, 0x07, 0x0A, 0x30, 0xB1, 0xB2, 0x00, 0x00, 0xC9 },
            bytes);
    }

    [Fact]
    public void Include_chain_macros_and_conditionals_flow_through_two_pass_session()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions());

        var sources = new Dictionary<string, string>
        {
            ["main.asm"] = """
        ORG   $4000
        $INCLUDE defs.inc
        EMIT_ZERO
        $IF1
        NOP
        $ENDIF
        $IF2
        NOP
        $ENDIF
        $CHAIN tail.asm
""",
            ["defs.inc"] = """
EMIT_ZERO: MACRO
        LD    A,0
        ENDM
""",
            ["tail.asm"] = """
        RET
        END
"""
        };

        var result = session.Execute(sources, "main.asm", config);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        // EMIT_ZERO -> AF, $IF2 NOP -> 00, tail RET -> C9
        Assert.Equal(new byte[] { 0xAF, 0x00, 0xC9 }, result.SourceObject!.Segments[0].CopyBytes());
    }

    [Fact]
    public void Cross_module_PUBLIC_EXTRN_links_with_compound_fixup_expression_and_library()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var linker = provider.GetRequiredService<ILinker>();
        var librarian = provider.GetRequiredService<ILibrarian>();
        var libraryFormat = provider.GetRequiredService<ILibraryFormat>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions());

        var libSource = """
                        PUBLIC SUB_FN
                        ORG   $3100
                SUB_FN: NOP
                        RET
                        END
                """;
        var mainSource = """
                        EXTRN SUB_FN
                        ORG   $3000
                        CALL  SUB_FN + 1
                        RET
                        END
                """;

        var libRes = session.Execute(new Dictionary<string, string> { ["lib.asm"] = libSource }, "lib.asm", config);
        var mainRes = session.Execute(new Dictionary<string, string> { ["main.asm"] = mainSource }, "main.asm", config);

        Assert.True(libRes.Success, string.Join("; ", libRes.Diagnostics.Select(d => d.Message)));
        Assert.True(mainRes.Success, string.Join("; ", mainRes.Diagnostics.Select(d => d.Message)));

        // Round-trip lib.obj through Librarian (using ObjectIOSourceObjectCodec)
        var createdArchive = librarian.Create([new LibraryModule("lib.obj", libRes.SourceObject!)]);
        Assert.True(createdArchive.IsSuccess);
        var openedArchive = librarian.Open(libraryFormat.Write(createdArchive.Value!));
        Assert.True(openedArchive.IsSuccess);

        var pulled = librarian.Select(openedArchive.Value!, ["SUB_FN"]);
        Assert.True(pulled.IsSuccess);

        // Link main.obj + pulled lib.obj (resolving CALL SUB_FN + 1 -> CD 01 31)
        var linkReq = SessionOptionsMapper.ToLinkRequest(new LinkOptions(LinkMode.RespectAllOrg));
        var linked = linker.Link(
            [
                new NamedSourceObject("main.obj", mainRes.SourceObject!),
                new NamedSourceObject(pulled.Value![0].ModuleName, pulled.Value![0].SourceObject)
            ],
            linkReq);

        Assert.True(linked.IsSuccess, linked.IsFailure ? linked.Error.Message : string.Empty);
        Assert.Equal(2, linked.Value!.Images.Count);
        Assert.Equal(new byte[] { 0xCD, 0x01, 0x31, 0xC9 }, linked.Value.Images[0].CopyBytes());
        Assert.Equal(new byte[] { 0x00, 0xC9 }, linked.Value.Images[1].CopyBytes());
    }

    [Fact]
    public void Listing_switches_and_Q6_interactive_port_work_end_to_end()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions
        {
            ListAddressesWithoutObject = true,
            ExpandTabsInListing = true,
            ListInPass1 = true,
            ConfirmBeforeSave = true
        });

        var prompts = new List<InteractivePromptKind>();
        var port = new InteractivePort(InteractiveNoResponseMode.ThrowException);
        port.PromptRequested += (_, args) =>
        {
            prompts.Add(args.Prompt.Kind);
            args.Respond(true);
        };

        var source = """
                    ORG   $3000
                    $HITKEY
                    RET
                    END
            """;

        var result = session.Execute(new Dictionary<string, string> { ["list.asm"] = source }, "list.asm", config, port);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.NotNull(result.Pass1Listing);
        Assert.NotNull(result.Pass2Listing);
        Assert.Contains("C9", result.Pass2Listing);
        Assert.Equal([InteractivePromptKind.HitKey, InteractivePromptKind.HitKey], prompts);

        Assert.True(session.ConfirmSave("out.bin", config, port));
        Assert.Equal(InteractivePromptKind.ConfirmBeforeSave, prompts[^1]);
    }

    [Fact]
    public void Source_SW_updates_switches_while_API_override_wins()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        // API pins K=false, leaves M unspecified so $SW +M takes effect
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions
        {
            AllowLowerCaseMnemonics = false
        });

        var source = """
                    $SW +M, +K
                    ORG $3000
                    NOP : RET
                    END
            """;

        var result = session.Execute(new Dictionary<string, string> { ["sw.asm"] = source }, "sw.asm", config);

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0x00, 0xC9 }, result.SourceObject!.Segments[0].CopyBytes());
        Assert.True(result.FinalSwitches.IsEnabled(SessionSwitchId.AllowMultiStatement));
        Assert.False(result.FinalSwitches.IsEnabled(SessionSwitchId.AllowLowerCaseMnemonics));
    }

    [Fact]
    public void Phase_error_is_reported_when_L_is_on_and_suppressed_when_L_is_off()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();

        // $IF1 emits an extra NOP only in pass 1, shifting DRIFT between pass 1 ($3001) and pass 2 ($3000).
        var source = """
        ORG   $3000
        $IF1
        NOP
        $ENDIF
DRIFT:  RET
        END
""";

        var lOnConfig = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions
        {
            CheckUndefinedInLabelDefinitions = true
        });
        var lOnResult = session.Execute(new Dictionary<string, string> { ["phase.asm"] = source }, "phase.asm", lOnConfig);
        Assert.False(lOnResult.Success);
        Assert.Contains(lOnResult.Diagnostics, d => d.Code.Value == "OHM-SYM-004");

        var lOffConfig = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions
        {
            CheckUndefinedInLabelDefinitions = false
        });
        var lOffResult = session.Execute(new Dictionary<string, string> { ["phase.asm"] = source }, "phase.asm", lOffConfig);
        Assert.True(lOffResult.Success, string.Join("; ", lOffResult.Diagnostics.Select(d => d.Message)));
        Assert.DoesNotContain(lOffResult.Diagnostics, d => d.Code.Value == "OHM-SYM-004");
    }

    [Fact]
    public void Two_pass_session_deduplicates_identical_diagnostics_and_explains_trailing_nul_padding()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions());

        var source = "ORG $3000\nFOO A,B\nRET\n\0";
        var result = session.Execute(new Dictionary<string, string> { ["dup.asm"] = source }, "dup.asm", config);

        Assert.False(result.Success);
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Equal(2, result.ProvenanceDiagnostics.Count);

        Assert.Equal("OHM-SYN-001", result.Diagnostics[0].Code.Value);
        Assert.Equal(2, result.Diagnostics[0].Location!.Value.Line);
        Assert.Equal("Syntax error: unknown mnemonic 'FOO'.", result.Diagnostics[0].Message);

        Assert.Equal("OHM-SYN-001", result.Diagnostics[1].Code.Value);
        Assert.Equal(4, result.Diagnostics[1].Location!.Value.Line);
        Assert.Equal("Syntax error: unexpected NUL byte (0x00) (file padding).", result.Diagnostics[1].Message);
        Assert.DoesNotContain("\0", result.Diagnostics[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_pass_session_keeps_pass_specific_diagnostics_alongside_deduplicated_ones()
    {
        using var provider = CreateProvider();
        var session = provider.GetRequiredService<IAssemblySession>();
        var config = SessionOptionsMapper.ToSessionConfiguration(new AssembleOptions());

        var source = """
        ORG   $3000
        FOO
        JP    UNDEF_TARGET
        END
""";
        var result = session.Execute(new Dictionary<string, string> { ["mixed.asm"] = source }, "mixed.asm", config);

        Assert.False(result.Success);
        Assert.Equal(2, result.Diagnostics.Count);
        Assert.Single(result.Diagnostics, d => d.Code.Value == "OHM-SYN-001" && d.Location!.Value.Line == 2);
        Assert.Single(result.Diagnostics, d => d.Code.Value == "OHM-SYM-002");
    }
}
