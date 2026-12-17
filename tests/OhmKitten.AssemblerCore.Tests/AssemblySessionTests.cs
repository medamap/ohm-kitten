using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.AssemblerCore.Tests;

public sealed class AssemblySessionTests
{
    private static readonly AssemblySessionConfiguration DefaultConfig = new("z80");

    [Fact]
    public void Execute_runs_pass1_then_pass2_and_returns_source_object_and_sorted_symbols()
    {
        var engine = new FakePassEngine
        {
            Pass2Symbols =
            [
                new SessionSymbolSnapshot("Z_END", "Label", 0x3002, 0),
                new SessionSymbolSnapshot("A_START", "Label", 0x3000, 1)
            ],
            Pass2Object = CreateEmptyObject()
        };
        var renderer = new FakeListingRenderer();
        var session = new AssemblySession(engine, renderer);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", DefaultConfig);

        Assert.True(result.Success);
        Assert.Equal([1, 2], engine.ExecutedPasses);
        Assert.True(engine.UndefinedChecked);
        Assert.True(engine.PhaseChecked);
        Assert.NotNull(result.SourceObject);
        Assert.Null(result.Pass1Listing);
        Assert.NotNull(result.Pass2Listing);
        Assert.Equal(["A_START", "Z_END"], result.Symbols.Select(s => s.Name).ToArray());
    }

    [Fact]
    public void Execute_emits_pass1_listing_when_switch_1_is_enabled()
    {
        var switches = SessionSwitchSet.FromApiOverrides(new Dictionary<SessionSwitchId, bool?>
        {
            [SessionSwitchId.ListInPass1] = true,
            [SessionSwitchId.ListAddressesWithoutObject] = true,
            [SessionSwitchId.ExpandTabsInListing] = true
        });
        var config = new AssemblySessionConfiguration("z80", switches);
        var engine = new FakePassEngine { Pass2Object = CreateEmptyObject() };
        var renderer = new FakeListingRenderer();
        var session = new AssemblySession(engine, renderer);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", config);

        Assert.True(result.Success);
        Assert.Equal("PASS1:A=True,T=True", result.Pass1Listing);
        Assert.Equal("PASS2:A=True,T=True", result.Pass2Listing);
    }

    [Fact]
    public void Execute_skips_phase_check_when_switch_L_is_off()
    {
        var switches = SessionSwitchSet.FromApiOverrides(new Dictionary<SessionSwitchId, bool?>
        {
            [SessionSwitchId.CheckUndefinedInLabelDefinitions] = false
        });
        var config = new AssemblySessionConfiguration("z80", switches);
        var engine = new FakePassEngine
        {
            Pass2Object = CreateEmptyObject(),
            PhaseDiagnostics = [MakeDiagnostic("OHM-SYM-004", "Phase error")]
        };
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", config);

        Assert.True(result.Success);
        Assert.False(engine.PhaseChecked);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Execute_aborts_before_pass2_when_switch_B_triggers_stop()
    {
        var switches = SessionSwitchSet.FromApiOverrides(new Dictionary<SessionSwitchId, bool?>
        {
            [SessionSwitchId.StopBatchOnError] = true
        });
        var config = new AssemblySessionConfiguration("z80", switches);
        var engine = new FakePassEngine
        {
            Pass1Diagnostics = [MakeDiagnostic("OHM-SYN-001", "Syntax error")],
            Pass2Object = CreateEmptyObject()
        };
        var port = InteractivePort.FromCallback(p => p.Kind == InteractivePromptKind.BatchErrorStop);
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "BAD" }, "main.asm", config, port);

        Assert.False(result.Success);
        Assert.True(result.AbortedByBatchStop);
        Assert.Equal([1], engine.ExecutedPasses);
        Assert.Single(result.Diagnostics);
        Assert.Null(result.SourceObject);
    }

    [Fact]
    public void Execute_mediates_hitkey_through_interactive_port()
    {
        var hitKeyCount = 0;
        var port = InteractivePort.FromCallback(prompt =>
        {
            if (prompt.Kind == InteractivePromptKind.HitKey)
            {
                hitKeyCount++;
            }

            return true;
        });
        var engine = new FakePassEngine
        {
            RequestHitKeyOnPass1 = true,
            Pass2Object = CreateEmptyObject()
        };
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "$HITKEY" }, "main.asm", DefaultConfig, port);

        Assert.True(result.Success);
        Assert.Equal(1, hitKeyCount);
    }

    [Fact]
    public void ConfirmSave_skips_prompt_when_question_switch_is_off_and_prompts_when_on()
    {
        var engine = new FakePassEngine();
        var session = new AssemblySession(engine);
        var prompts = new List<InteractivePrompt>();
        var port = InteractivePort.FromCallback(prompt =>
        {
            prompts.Add(prompt);
            return false;
        });

        Assert.True(session.ConfirmSave("out.bin", DefaultConfig, port));
        Assert.Empty(prompts);

        var switches = SessionSwitchSet.FromApiOverrides(new Dictionary<SessionSwitchId, bool?>
        {
            [SessionSwitchId.ConfirmBeforeSave] = true
        });
        var confirmConfig = new AssemblySessionConfiguration("z80", switches);

        Assert.False(session.ConfirmSave("out.bin", confirmConfig, port));
        Assert.Single(prompts);
        Assert.Equal(InteractivePromptKind.ConfirmBeforeSave, prompts[0].Kind);
    }

    [Fact]
    public void Execute_restarts_source_switches_on_pass2_and_aggregates_provenance_diagnostics()
    {
        var engine = new FakePassEngine
        {
            ApplySwOnPass1 = "+M",
            Pass2Diagnostics = [MakeDiagnostic("OHM-GEN-001", "Missing ORG!")],
            AttachProvenance = true
        };
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", DefaultConfig);

        Assert.False(result.Success);
        Assert.False(engine.Pass2StartedWithM);
        Assert.Single(result.Diagnostics);
        Assert.Single(result.ProvenanceDiagnostics);
        Assert.Null(result.SourceObject);
    }

    [Fact]
    public void Execute_folds_identical_diagnostics_reported_in_both_passes()
    {
        var d1 = MakeDiagnostic("OHM-SYN-001", "Syntax error: no operand pattern of 'ADD' matches 2 operands.", line: 10, column: 5);
        var d2 = MakeDiagnostic("OHM-SYN-001", "Syntax error: unexpected NUL byte (0x00) (file padding).", line: 600, column: 1);
        var engine = new FakePassEngine
        {
            Pass1Diagnostics = [d1, d2],
            Pass2Diagnostics = [d1, d2],
            AttachProvenance = true
        };
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", DefaultConfig);

        Assert.False(result.Success);
        Assert.Equal([d1, d2], result.Diagnostics);
        Assert.Equal(2, result.ProvenanceDiagnostics.Count);
        Assert.Equal([d1, d2], result.ProvenanceDiagnostics.Select(p => p.Diagnostic).ToArray());
    }

    [Fact]
    public void Execute_preserves_diagnostics_whose_message_code_or_location_changes_between_passes()
    {
        var pass1Msg = MakeDiagnostic("OHM-SYN-004", "Illegal expression: unresolved forward symbol 'FWD'.", line: 5, column: 1);
        var pass2Msg = MakeDiagnostic("OHM-SYN-004", "Illegal expression: division by zero.", line: 5, column: 1);

        var pass1Code = MakeDiagnostic("OHM-SYN-001", "Same message.", line: 6, column: 1);
        var pass2Code = MakeDiagnostic("OHM-GEN-005", "Same message.", line: 6, column: 1);

        var pass1Col = MakeDiagnostic("OHM-SYN-001", "Same message.", line: 7, column: 1);
        var pass2Col = MakeDiagnostic("OHM-SYN-001", "Same message.", line: 7, column: 5);

        var engine = new FakePassEngine
        {
            Pass1Diagnostics = [pass1Msg, pass1Code, pass1Col],
            Pass2Diagnostics = [pass2Msg, pass2Code, pass2Col],
            AttachProvenance = true
        };
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", DefaultConfig);

        Assert.False(result.Success);
        Assert.Equal([pass1Msg, pass1Code, pass1Col, pass2Msg, pass2Code, pass2Col], result.Diagnostics);
        Assert.Equal(6, result.ProvenanceDiagnostics.Count);
    }

    [Fact]
    public void Execute_preserves_within_pass_multiplicity_while_folding_cross_pass_duplicates()
    {
        var repeated = MakeDiagnostic("OHM-SYN-001", "Syntax error: repeated body error.", line: 12, column: 1);
        var engine = new FakePassEngine
        {
            Pass1Diagnostics = [repeated, repeated],
            Pass2Diagnostics = [repeated, repeated],
            AttachProvenance = true
        };
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "NOP" }, "main.asm", DefaultConfig);

        Assert.False(result.Success);
        Assert.Equal([repeated, repeated], result.Diagnostics);
        Assert.Equal(2, result.ProvenanceDiagnostics.Count);
    }

    [Fact]
    public void Execute_does_not_reprompt_batch_stop_for_folded_pass2_duplicate()
    {
        var switches = SessionSwitchSet.FromApiOverrides(new Dictionary<SessionSwitchId, bool?>
        {
            [SessionSwitchId.StopBatchOnError] = true
        });
        var config = new AssemblySessionConfiguration("z80", switches);
        var diag = MakeDiagnostic("OHM-SYN-001", "Syntax error: unknown mnemonic 'FOO'.", line: 2, column: 1);
        var engine = new FakePassEngine
        {
            Pass1Diagnostics = [diag],
            Pass2Diagnostics = [diag]
        };
        var promptCount = 0;
        var port = InteractivePort.FromCallback(prompt =>
        {
            if (prompt.Kind == InteractivePromptKind.BatchErrorStop)
            {
                promptCount++;
            }

            return false;
        });
        var session = new AssemblySession(engine);

        var result = session.Execute(new Dictionary<string, string> { ["main.asm"] = "FOO" }, "main.asm", config, port);

        Assert.False(result.Success);
        Assert.False(result.AbortedByBatchStop);
        Assert.Equal(1, promptCount);
        Assert.Equal([diag], result.Diagnostics);
    }

    private static Diagnostic MakeDiagnostic(string codeText, string message, int line = 1, int column = 1)
    {
        Assert.True(DiagnosticCode.TryCreate(codeText, out var code));
        return new Diagnostic(code, new SourceLocation("main.asm", line, column), message);
    }

    private static SourceObject CreateEmptyObject() =>
        new(
            new SourceObjectMetadata("z80", "ohm-z80", "1.0", "1.0.0", AssemblySessionConfiguration.DefaultCredits),
            Array.Empty<Segment>());

    private sealed class FakePassState : ISessionPassState
    {
        public FakePassState(int passNumber, IReadOnlyList<SessionSymbolSnapshot> symbols)
        {
            PassNumber = passNumber;
            Symbols = symbols;
        }

        public int PassNumber { get; }

        public IReadOnlyList<SessionSymbolSnapshot> Symbols { get; }
    }

    private sealed class FakePassEngine : ISessionPassEngine
    {
        public List<int> ExecutedPasses { get; } = new();
        public IReadOnlyList<Diagnostic> Pass1Diagnostics { get; init; } = Array.Empty<Diagnostic>();
        public IReadOnlyList<Diagnostic> Pass2Diagnostics { get; init; } = Array.Empty<Diagnostic>();
        public IReadOnlyList<Diagnostic> UndefinedDiagnostics { get; init; } = Array.Empty<Diagnostic>();
        public IReadOnlyList<Diagnostic> PhaseDiagnostics { get; init; } = Array.Empty<Diagnostic>();
        public IReadOnlyList<SessionSymbolSnapshot> Pass2Symbols { get; init; } = Array.Empty<SessionSymbolSnapshot>();
        public SourceObject? Pass2Object { get; init; }
        public bool RequestHitKeyOnPass1 { get; init; }
        public string? ApplySwOnPass1 { get; init; }
        public bool AttachProvenance { get; init; }
        public bool Pass2StartedWithM { get; private set; }
        public bool UndefinedChecked { get; private set; }
        public bool PhaseChecked { get; private set; }

        public SessionPassExecutionResult ExecutePass(SessionPassRequest request, ISessionRuntimeBridge bridge)
        {
            ExecutedPasses.Add(request.PassNumber);

            if (request.PassNumber == 1)
            {
                if (ApplySwOnPass1 is not null)
                {
                    bridge.TryApplySourceSwitches(ApplySwOnPass1);
                }

                if (RequestHitKeyOnPass1)
                {
                    bridge.RequestHitKey("hit key", new SourceLocation("main.asm", 1, 1));
                }

                foreach (var d in Pass1Diagnostics)
                {
                    bridge.ReportDiagnostic(d, AttachProvenance ? LineProvenance.FromOrigin(new SourceLocation("main.asm", 1, 1)) : null);
                }

                return new SessionPassExecutionResult(new FakePassState(1, Array.Empty<SessionSymbolSnapshot>()));
            }

            Pass2StartedWithM = bridge.CurrentSwitches.IsEnabled(SessionSwitchId.AllowMultiStatement);
                foreach (var d in Pass2Diagnostics)
                {
                    bridge.ReportDiagnostic(d, AttachProvenance ? LineProvenance.FromOrigin(new SourceLocation("main.asm", 1, 1)) : null);
                }

            return new SessionPassExecutionResult(new FakePassState(2, Pass2Symbols), sourceObject: Pass2Object);
        }

        public IReadOnlyList<Diagnostic> CollectUndefinedDiagnostics(ISessionPassState pass1State, ISessionPassState pass2State)
        {
            UndefinedChecked = true;
            return UndefinedDiagnostics;
        }

        public IReadOnlyList<Diagnostic> CheckPhase(ISessionPassState pass1State, ISessionPassState pass2State)
        {
            PhaseChecked = true;
            return PhaseDiagnostics;
        }
    }

    private sealed class FakeListingRenderer : ISessionListingRenderer
    {
        public string Render(string credits, int passNumber, IReadOnlyList<SessionListingRow> rows, bool listAddressesWithoutObject, bool expandTabsInListing) =>
            $"PASS{passNumber}:A={listAddressesWithoutObject},T={expandTabsInListing}";
    }
}
