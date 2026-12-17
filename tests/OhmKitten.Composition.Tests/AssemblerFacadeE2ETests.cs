using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Presentation;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Library.Domain;
using OhmKitten.Linker.Domain;
using OhmKitten.Options.Domain;
using Xunit;

namespace OhmKitten.Composition.Tests;

public sealed class AssemblerFacadeE2ETests
{
    private static OhmAssembler CreateZ80Assembler() =>
        OhmAssembler.Create(b => b.AddCpuPack(SessionZ80TestPackFixture.BuildZ80Pack()));

    [Fact]
    public void Core_IAssemblerFacade_via_AddOhmComposition_assembles_dynamic_source_to_expected_bytes()
    {
        var services = new ServiceCollection();
        services.AddOhmComposition([SessionZ80TestPackFixture.BuildZ80Pack()]);
        using var provider = services.BuildServiceProvider();

        var facade = provider.GetRequiredService<IAssemblerFacade>();
        const string source = """
                    ORG   $3000
            START:  LD    A,0
                    LD    A,00H
                    RET
                    END
            """;

        var result = facade.Assemble(source, entrySource: "main.asm");

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0xAF, 0x3E, 0x00, 0xC9 }, result.Image.ToArray());
        Assert.Single(result.PlacedImages);
        Assert.Equal((ushort)0x3000, result.PlacedImages[0].StartAddress.Value);
        Assert.Contains(result.Symbols, s => s.Name == "START" && s.Value == 0x3000);
        Assert.NotNull(result.Listing);

        var objResult = facade.AssembleToObject(
            new Dictionary<string, string> { ["main.asm"] = source },
            "main.asm");
        Assert.True(objResult.IsSuccess);
        Assert.Equal(new byte[] { 0xAF, 0x3E, 0x00, 0xC9 }, objResult.Value.Segments[0].CopyBytes());
    }

    [Fact]
    public void Design_v1_section_8_1_dynamic_source_and_named_set_include_produce_expected_bytes()
    {
        using var asm = CreateZ80Assembler();

        var sources = new Dictionary<string, string>
        {
            ["main"] = """
                    ORG   $4000
                    $INCLUDE helper.inc
                    JP    DONE
            DONE:   RET
                    END
            """,
            ["helper.inc"] = """
                    LD    A,0
                    LD    A,00H
            """
        };

        var result = asm.Assemble(
            sources: sources,
            entrySource: "main",
            options: new AssembleOptions { Cpu = CpuId.Z80 });

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        // $4000: LD A,0 (AF)
        // $4001: LD A,00H (3E 00)
        // $4003: JP DONE (C3 06 40)
        // $4006: RET (C9)
        Assert.Equal(new byte[] { 0xAF, 0x3E, 0x00, 0xC3, 0x06, 0x40, 0xC9 }, result.Image.ToArray());
        Assert.Single(result.PlacedImages);
        Assert.Equal((ushort)0x4000, result.PlacedImages[0].StartAddress.Value);
        Assert.Contains(result.Symbols, s => s.Name == "DONE" && s.Value == 0x4006);
        Assert.NotNull(result.SourceObject);
        Assert.NotNull(result.Listing);
    }

    [Fact]
    public void Assemble_returns_diagnostics_on_errors_and_throws_only_on_API_misuse()
    {
        using var asm = CreateZ80Assembler();

        var errorResult = asm.Assemble("""
                    ORG   $2000
                    JP    MISSING_LABEL
                    END
            """);

        Assert.False(errorResult.Success);
        Assert.True(errorResult.Image.IsEmpty);
        Assert.NotEmpty(errorResult.Diagnostics);

        // API misuse throws exceptions (§8.1)
        Assert.Throws<ArgumentNullException>(() => asm.Assemble((IReadOnlyDictionary<string, string>)null!, "main"));
        Assert.Throws<ArgumentNullException>(() => asm.Assemble((string)null!, "main"));
        Assert.Throws<ArgumentException>(() => asm.Assemble("NOP", ""));
        Assert.Throws<InvalidOperationException>(() =>
            asm.Assemble("ORG $1000\nNOP\nEND", options: new AssembleOptions { Cpu = new CpuId("6502") }));
    }

    [Fact]
    public void AssembleToObject_Library_and_Link_pull_only_referenced_modules_and_resolve_externals()
    {
        using var asm = CreateZ80Assembler();

        var mainObj = asm.AssembleToObject("""
                    ORG   $1000
                    EXTRN SUB1
                    JP    SUB1
                    RET
                    END
            """, "main.asm");
        Assert.True(mainObj.IsSuccess, mainObj.IsFailure ? mainObj.Error.Message : string.Empty);

        var sub1Obj = asm.AssembleToObject("""
                    ORG   $2000
                    PUBLIC SUB1
            SUB1:   LD    A,0
                    RET
                    END
            """, "sub1.asm");
        Assert.True(sub1Obj.IsSuccess, sub1Obj.IsFailure ? sub1Obj.Error.Message : string.Empty);

        var unusedObj = asm.AssembleToObject("""
                    ORG   $3000
                    PUBLIC UNUSED
            UNUSED: NOP
                    RET
                    END
            """, "unused.asm");
        Assert.True(unusedObj.IsSuccess, unusedObj.IsFailure ? unusedObj.Error.Message : string.Empty);

        // Library.Create -> Library.Add -> Write -> Library.Open round-trip
        var created = asm.Library.Create([new LibraryModule("sub1.asm", sub1Obj.Value)]);
        Assert.True(created.IsSuccess);

        var extended = asm.Library.Add(created.Value, new LibraryModule("unused.asm", unusedObj.Value));
        Assert.True(extended.IsSuccess);

        var archiveBytes = asm.Library.Write(extended.Value);
        var reopened = asm.Library.Open(archiveBytes);
        Assert.True(reopened.IsSuccess);
        Assert.Equal(2, reopened.Value.Modules.Count);

        // Link with library: only sub1.asm is pulled, unused.asm ($3000) is excluded
        var linked = asm.Link(
            [new NamedSourceObject("main.asm", mainObj.Value)],
            new LinkOptions(LinkMode.RespectAllOrg),
            [reopened.Value]);

        Assert.True(linked.IsSuccess, linked.IsFailure ? linked.Error.Message : string.Empty);
        Assert.Equal(2, linked.Value.Images.Count);
        Assert.Equal((ushort)0x1000, linked.Value.Images[0].StartAddress.Value);
        Assert.Equal(new byte[] { 0xC3, 0x00, 0x20, 0xC9 }, linked.Value.Images[0].CopyBytes());
        Assert.Equal((ushort)0x2000, linked.Value.Images[1].StartAddress.Value);
        Assert.Equal(new byte[] { 0xAF, 0xC9 }, linked.Value.Images[1].CopyBytes());
    }

    [Fact]
    public void Q6_interactive_port_supports_callback_event_and_no_response_modes()
    {
        using var asm = CreateZ80Assembler();
        const string sourceWithHitKeyAndError = """
                    ORG   $1000
                    $HITKEY
                    JP    NO_SUCH_SYM
                    END
            """;

        // 1. Callback mode
        var callbackPrompts = new List<InteractivePromptKind>();
        var callbackPort = InteractivePort.FromCallback(prompt =>
        {
            callbackPrompts.Add(prompt.Kind);
            return prompt.Kind == InteractivePromptKind.ConfirmBeforeSave ? false : prompt.DefaultAnswer;
        });

        var cbResult = asm.Assemble(
            sourceWithHitKeyAndError,
            options: new AssembleOptions { StopBatchOnError = true },
            interactivePort: callbackPort);

        Assert.False(cbResult.Success);
        Assert.False(cbResult.AbortedByBatchStop);
        Assert.Contains(InteractivePromptKind.HitKey, callbackPrompts);
        Assert.Contains(InteractivePromptKind.BatchErrorStop, callbackPrompts);
        Assert.False(asm.ConfirmSave("out.bin", new AssembleOptions { ConfirmBeforeSave = true }, callbackPort));

        // 2. Messaging-style event mode
        var eventPort = new InteractivePort(InteractiveNoResponseMode.ThrowException);
        var eventPrompts = new List<InteractivePromptKind>();
        eventPort.PromptRequested += (_, e) =>
        {
            eventPrompts.Add(e.Prompt.Kind);
            e.Respond(e.Prompt.Kind == InteractivePromptKind.BatchErrorStop);
        };

        var evResult = asm.Assemble(
            sourceWithHitKeyAndError,
            options: new AssembleOptions { StopBatchOnError = true },
            interactivePort: eventPort);

        Assert.True(evResult.AbortedByBatchStop);
        Assert.Contains(InteractivePromptKind.HitKey, eventPrompts);
        Assert.Contains(InteractivePromptKind.BatchErrorStop, eventPrompts);

        // 3. Unanswered prompt: UseDefaultResponse vs ThrowException
        var defaultResult = asm.Assemble(
            sourceWithHitKeyAndError,
            options: new AssembleOptions
            {
                StopBatchOnError = true,
                NoResponsePolicy = InteractiveNoResponsePolicy.UseDefaultResponse
            });
        Assert.False(defaultResult.AbortedByBatchStop);

        Assert.Throws<InteractiveNoResponseException>(() =>
            asm.Assemble(
                sourceWithHitKeyAndError,
                options: new AssembleOptions
                {
                    StopBatchOnError = true,
                    NoResponsePolicy = InteractiveNoResponsePolicy.ThrowException
                }));
    }

    [Fact]
    public async Task Q8_facade_is_stateless_and_thread_safe_across_concurrent_calls()
    {
        using var asm = CreateZ80Assembler();

        // First call defines SECRET_LABEL; second call must NOT see it (no hot-start carry-over; Q8).
        var first = asm.Assemble("""
                    ORG   $1000
            SECRET_LABEL: NOP
                    END
            """);
        Assert.True(first.Success);

        var second = asm.Assemble("""
                    ORG   $1000
                    JP    SECRET_LABEL
                    END
            """);
        Assert.False(second.Success);
        Assert.NotEmpty(second.Diagnostics);

        // Concurrent calls on the same immutable OhmAssembler instance
        var tasks = Enumerable.Range(0, 16).Select(i => Task.Run(() =>
        {
            var imm = (byte)(i + 1);
            var src = $"        ORG $2000\n        LD A,{imm:X2}H\n        RET\n        END\n";
            var res = asm.Assemble(src, $"worker_{i}.asm");
            Assert.True(res.Success, string.Join("; ", res.Diagnostics.Select(d => d.Message)));
            Assert.Equal(new byte[] { 0x3E, imm, 0xC9 }, res.Image.ToArray());
        })).ToArray();

        await Task.WhenAll(tasks);
    }

    [Fact]
    public void Facade_end_to_end_discriminates_JR_conditions_and_rejects_unbacked_condition()
    {
        using var asm = OhmAssembler.Create(b => b.AddCpuPack(BuildZ80ConditionalJrPack()));

        const string validSource = """
                    ORG   $1000
                    JR    NZ,5
                    JR    Z,1
                    JR    NC,3
                    END
            """;

        var ok = asm.Assemble(validSource, entrySource: "jr_cond.asm");

        Assert.True(ok.Success, string.Join("; ", ok.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0x20, 0x05, 0x28, 0x01, 0x30, 0x03 }, ok.Image.ToArray());

        const string invalidSource = """
                    ORG   $1000
                    JR    C,5
                    END
            """;

        var rejected = asm.Assemble(invalidSource, entrySource: "jr_c.asm");

        Assert.False(rejected.Success);
        Assert.True(rejected.Image.IsEmpty);
        Assert.Contains(rejected.Diagnostics, d => d.Code.Value == "OHM-SYN-001");
    }

    [Fact]
    public void Facade_end_to_end_accepts_canonical_symbols_and_colonless_MSP_EQU()
    {
        using var asm = OhmAssembler.Create(b => b.AddCpuPack(BuildZ80CallJpPack()));

        const string source = """
#COLD      EQU     1FFDH
#POKE@     EQU     1F97H
[HL]       EQU     1F81H
MSP        EQU     2
           ORG     $C000
           #COLD
           #POKE@
           [HLxA]
           DW      !XC+1
           DW      MSP
[SPSCH]    DM      "A"
!XC:       DS      2
[HLxA]:    RET
           END
""";

        var result = asm.Assemble(source, entrySource: "sym.asm");

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        // $C000: CALL 1FFDH -> CD FD 1F
        // $C003: CALL 1F97H -> CD 97 1F
        // $C006: CALL [HLxA] ($C010) -> CD 10 C0
        // $C009: DW !XC+1 ($C00E+1 = $C00F) -> 0F C0
        // $C00B: DW MSP (2) -> 02 00
        // $C00D: DM "A" -> 41
        // $C00E: DS 2 -> 00 00
        // $C010: RET -> C9
        Assert.Equal(
            new byte[]
            {
                0xCD, 0xFD, 0x1F,
                0xCD, 0x97, 0x1F,
                0xCD, 0x10, 0xC0,
                0x0F, 0xC0,
                0x02, 0x00,
                0x41,
                0x00, 0x00,
                0xC9
            },
            result.Image.ToArray());
    }

    [Fact]
    public void Facade_end_to_end_headless_call_numeric_and_ret_tail_jump_rules()
    {
        using var asm = OhmAssembler.Create(b => b.AddCpuPack(BuildZ80CallJpPack()));

        const string source = """
        ORG   $3000
        SUB
        1000H
        1234
        SUB RET
        1000H RET
        CALL SUB RET
        SUB : RET
        IF Z SUB RET
        IF Z JP SUB
        IF Z : SUB : RET
        CALL Z,SUB RET
        CALL Z,SUB : RET
SUB:    RET
        END
""";

        var result = asm.Assemble(
            source,
            entrySource: "call_rules.asm",
            options: new AssembleOptions { AllowMultiStatement = true });

        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        // Layout (each CALL/JP is 3 bytes, RET is 1 byte):
        // $3000: SUB              -> CALL $3026 (CD 26 30)
        // $3003: 1000H            -> CALL $1000 (CD 00 10)
        // $3006: 1234             -> CALL $04D2 (CD D2 04)
        // $3009: SUB RET          -> JP $3026   (C3 26 30)
        // $300C: 1000H RET        -> JP $1000   (C3 00 10)
        // $300F: CALL SUB RET     -> JP $3026   (C3 26 30)
        // $3012: SUB : RET        -> JP $3026   (C3 26 30)
        // $3015: IF Z SUB RET     -> JP Z,$3026 (CA 26 30)
        // $3018: IF Z JP SUB      -> JP Z,$3026 (CA 26 30)
        // $301B: IF Z : SUB : RET -> JP Z,$3026 (CA 26 30)
        // $301E: CALL Z,SUB RET   -> CALL Z,$3026; RET (CC 26 30 C9) — NOT replaced
        // $3022: CALL Z,SUB : RET -> CALL Z,$3026; RET (CC 26 30 C9) — NOT replaced
        // $3026: SUB: RET         -> C9
        Assert.Equal(
            new byte[]
            {
                0xCD, 0x26, 0x30,
                0xCD, 0x00, 0x10,
                0xCD, 0xD2, 0x04,
                0xC3, 0x26, 0x30,
                0xC3, 0x00, 0x10,
                0xC3, 0x26, 0x30,
                0xC3, 0x26, 0x30,
                0xCA, 0x26, 0x30,
                0xCA, 0x26, 0x30,
                0xCA, 0x26, 0x30,
                0xCC, 0x26, 0x30, 0xC9,
                0xCC, 0x26, 0x30, 0xC9,
                0xC9
            },
            result.Image.ToArray());

        // $-prefixed numeric literal cannot omit CALL (manual rule)
        const string dollarNumeric = """
        ORG   $3000
        $1000
        END
""";
        var rejected = asm.Assemble(dollarNumeric, entrySource: "dollar_call.asm");
        Assert.False(rejected.Success);
        Assert.Contains(rejected.Diagnostics, d => d.Code.Value == "OHM-SYN-001");
    }

    [Fact]
    public void Facade_end_to_end_percent_switch_controls_percent_leading_symbols()
    {
        using var asm = OhmAssembler.Create(b => b.AddCpuPack(BuildZ80CallJpPack()));

        const string source = """
        ORG   $3000
        %SUB
%SUB:   RET
        END
""";

        var offResult = asm.Assemble(source, entrySource: "pct_off.asm", options: new AssembleOptions { AllowPercentLeadingSymbols = false });
        Assert.False(offResult.Success);
        Assert.Contains(offResult.Diagnostics, d => d.Code.Value == "OHM-SYN-002");

        var onResult = asm.Assemble(source, entrySource: "pct_on.asm", options: new AssembleOptions { AllowPercentLeadingSymbols = true });
        Assert.True(onResult.Success, string.Join("; ", onResult.Diagnostics.Select(d => d.Message)));
        Assert.Equal(new byte[] { 0xCD, 0x03, 0x30, 0xC9 }, onResult.Image.ToArray());
    }

    [Fact]
    public void Facade_end_to_end_accepts_bracket_blocks_post_test_loops_and_full_block_if_forms()
    {
        using var asm = OhmAssembler.Create(b => b.AddCpuPack(BuildZ80CallJpPack()));

        const string source = """
        ORG   $3000
[WORK]  EQU   1F81H
        [
          DO B,8 [
            IF C THEN [SUB]
          ]
          WHILE A<>0 {
            [SUB]
          }
          IF A=1 :
            [SUB]
          ELSEIF A=2 :
            [SUB]
          ELSE
            [SUB]
          ENDIF
          [ [SUB] ] UNTIL C
        ]
[SUB]:  RET
        END
""";

        var result = asm.Assemble(source, entrySource: "struct_full.asm", options: new AssembleOptions { AllowMultiStatement = true });
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Facade_end_to_end_evaluates_char_literals_unary_signs_dollar_no_and_full_conditions()
    {
        using var asm = CreateZ80Assembler();

        const string source = """
        ORG   $3000
MSP     EQU   10
        LD    A,0
        LD    A,00H
        LD    A,"7"
        LD    A,'7'
        LD    A,080H
        LD    A,+MSP/2
        LD    A,$NO
        IF A="7" OR A="4" OR BIT(2,B)=0 THEN
          RET
        FI
        IF A=-128 THEN
          RET
        FI
        IF H<080H THEN
          RET
        FI
        IF HL>8191*2 THEN
          RET
        FI
        IF (DE)="-" THEN
          RET
        FI
        END
""";

        var result = asm.Assemble(source, entrySource: "expr_full.asm");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code.Value}:{d.Location?.Line}: {d.Message}")));
        Assert.Empty(result.Diagnostics);

        // Line 3: LD A,0    -> AF (decimal 0 notation preserved)
        // Line 4: LD A,00H  -> 3E 00 (hex 00H notation preserved)
        // Line 5: LD A,"7"  -> 3E 37
        // Line 6: LD A,'7'  -> 3E 37
        // Line 7: LD A,080H -> 3E 80
        // Line 8: LD A,+MSP/2 -> 3E 05
        // Line 9: LD A,$NO  -> 3E 09 (1-based line number 9)
        var bytes = result.Image.ToArray();
        Assert.Equal(
            new byte[]
            {
                0xAF,
                0x3E, 0x00,
                0x3E, 0x37,
                0x3E, 0x37,
                0x3E, 0x80,
                0x3E, 0x05,
                0x3E, 0x09,
                0xC9, 0xC9, 0xC9, 0xC9, 0xC9
            },
            bytes);
    }

    private static ResolvedCpuPack BuildZ80CallJpPack()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        var loader = services.BuildServiceProvider().GetRequiredService<ICpuPackLoader>();

        var pack = new CpuPack(
            packId: new CpuPackId("Z80"),
            formatVersion: CpuPackFormatVersion.Current,
            basePackId: null,
            ownSubset: new CpuSubsetId("z80"),
            addressModel: new AddressModel(16, 8, PackEndianness.LittleEndian),
            registers: Array.Empty<RegisterDefinition>(),
            conditionCodes: new[]
            {
                new ConditionCodeDefinition("NZ", 0),
                new ConditionCodeDefinition("Z", 1),
                new ConditionCodeDefinition("NC", 2),
                new ConditionCodeDefinition("C", 3),
            },
            subsets: new[] { new CpuSubsetId("z80") },
            addressingModes: new[]
            {
                new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
                new AddressingModeDefinition("Imm16", CpuOperandValueKind.Address, OperandNotationKind.Immediate),
            },
            instructions: new[]
            {
                new InstructionDefinition(
                    "RET",
                    Array.Empty<OperandPattern>(),
                    new EncodingRule(new[] { new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xC9)) }, null) }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Corroborated,
                    null),
                new InstructionDefinition(
                    "CALL",
                    new[] { new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null) },
                    new EncodingRule(new[]
                    {
                        new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xCD)) }, null),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(0)) }, null),
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Corroborated,
                    null),
                new InstructionDefinition(
                    "CALL",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "Z"),
                        new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null),
                    },
                    new EncodingRule(new[]
                    {
                        new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xCC)) }, null),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(1)) }, null),
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Corroborated,
                    null),
                new InstructionDefinition(
                    "JP",
                    new[] { new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null) },
                    new EncodingRule(new[]
                    {
                        new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xC3)) }, null),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(0)) }, null),
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Corroborated,
                    null),
                new InstructionDefinition(
                    "JP",
                    new[]
                    {
                        new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, "Z"),
                        new OperandPattern("Imm16", CpuOperandValueKind.Address, 16, null),
                    },
                    new EncodingRule(new[]
                    {
                        new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(0xCA)) }, null),
                        new EncodingWord(16, new[] { new EncodingField("nn", 16, 0, FieldValueSource.FromOperand(1)) }, null),
                    }),
                    null,
                    Array.Empty<CpuSubsetId>(),
                    InstructionStatus.Documented,
                    Array.Empty<CpuRevisionId>(),
                    EvidenceConfidence.Corroborated,
                    null),
            },
            stateVariables: Array.Empty<AssemblerStateVariable>(),
            stateTransitions: Array.Empty<StateTransition>(),
            optimizationRules: Array.Empty<NotationOptimizationRule>(),
            branchRules: Array.Empty<BranchRangeRule>(),
            loweringRules: Array.Empty<ConditionLoweringRule>(),
            diagnostics: Array.Empty<CpuDiagnosticDefinition>(),
            dialectMappings: Array.Empty<DialectMapping>(),
            extendedNotations: Array.Empty<ExtendedNotationRule>(),
            delta: Array.Empty<DeltaItem>(),
            verificationKit: PackVerificationKit.Empty);

        var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(resolved.Success, string.Join("; ", resolved.Diagnostics.Select(d => d.Message)));
        return resolved.Resolved!;
    }

    private static ResolvedCpuPack BuildZ80ConditionalJrPack()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        var loader = services.BuildServiceProvider().GetRequiredService<ICpuPackLoader>();

        var pack = new CpuPack(
            packId: new CpuPackId("Z80"),
            formatVersion: CpuPackFormatVersion.Current,
            basePackId: null,
            ownSubset: new CpuSubsetId("z80"),
            addressModel: new AddressModel(16, 8, PackEndianness.LittleEndian),
            registers: Array.Empty<RegisterDefinition>(),
            conditionCodes: new[]
            {
                new ConditionCodeDefinition("NZ", 0),
                new ConditionCodeDefinition("Z", 1),
                new ConditionCodeDefinition("NC", 2),
                new ConditionCodeDefinition("C", 3),
            },
            subsets: new[] { new CpuSubsetId("z80") },
            addressingModes: new[]
            {
                new AddressingModeDefinition("Cond", CpuOperandValueKind.Condition, OperandNotationKind.Condition),
                new AddressingModeDefinition("Imm8", CpuOperandValueKind.Integer, OperandNotationKind.Immediate),
            },
            instructions: new[]
            {
                JrFixed("NZ", 0x20),
                JrFixed("Z", 0x28),
                JrFixed("NC", 0x30),
            },
            stateVariables: Array.Empty<AssemblerStateVariable>(),
            stateTransitions: Array.Empty<StateTransition>(),
            optimizationRules: Array.Empty<NotationOptimizationRule>(),
            branchRules: Array.Empty<BranchRangeRule>(),
            loweringRules: Array.Empty<ConditionLoweringRule>(),
            diagnostics: Array.Empty<CpuDiagnosticDefinition>(),
            dialectMappings: Array.Empty<DialectMapping>(),
            extendedNotations: Array.Empty<ExtendedNotationRule>(),
            delta: Array.Empty<DeltaItem>(),
            verificationKit: PackVerificationKit.Empty);

        var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());
        Assert.True(resolved.Success, string.Join("; ", resolved.Diagnostics.Select(d => d.Message)));
        return resolved.Resolved!;
    }

    private static InstructionDefinition JrFixed(string condition, byte opcode) =>
        new(
            "JR",
            new[]
            {
                new OperandPattern("Cond", CpuOperandValueKind.Condition, 8, null, condition),
                new OperandPattern("Imm8", CpuOperandValueKind.Integer, 8, null),
            },
            new EncodingRule(new[]
            {
                new EncodingWord(8, new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(opcode)) }, null),
                new EncodingWord(8, new[] { new EncodingField("e", 8, 0, FieldValueSource.FromOperand(1)) }, null),
            }),
            null,
            Array.Empty<CpuSubsetId>(),
            InstructionStatus.Documented,
            Array.Empty<CpuRevisionId>(),
            EvidenceConfidence.Corroborated,
            null);
}
