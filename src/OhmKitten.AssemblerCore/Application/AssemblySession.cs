using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Stateless orchestrator for one two-pass assembly session.
/// Each <see cref="Execute(ISourceStore, string, AssemblySessionConfiguration, IInteractivePort?)"/>
/// call owns its own pass state and diagnostics (thread-safe, no hot-start carry-over; Q8).
/// </summary>
public sealed class AssemblySession : IAssemblySession
{
    private readonly ISessionPassEngine _passEngine;
    private readonly ISessionListingRenderer? _listingRenderer;

    public AssemblySession(
        ISessionPassEngine passEngine,
        ISessionListingRenderer? listingRenderer = null)
    {
        ArgumentNullException.ThrowIfNull(passEngine);

        _passEngine = passEngine;
        _listingRenderer = listingRenderer;
    }

    /// <inheritdoc />
    public AssemblySessionResult Execute(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssemblySessionConfiguration configuration,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return Execute(NamedSourceSetStore.FromDictionary(sources), entrySource, configuration, interactivePort);
    }

    /// <inheritdoc />
    public AssemblySessionResult Execute(
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration configuration,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);
        ArgumentNullException.ThrowIfNull(configuration);

        var port = interactivePort ?? new InteractivePort(configuration.NoResponseMode);
        var diagnostics = new List<Diagnostic>();
        var provenanceDiagnostics = new List<ProvenanceDiagnostic>();
        var pass1DiagnosticCounts = new Dictionary<Diagnostic, int>();
        var pass1ProvenanceCounts = new Dictionary<Diagnostic, int>();

        // Pass 1
        var pass1Bridge = new RuntimeBridge(
            configuration.Switches,
            port,
            diagnostics,
            provenanceDiagnostics,
            recordCounts: pass1DiagnosticCounts,
            recordProvenanceCounts: pass1ProvenanceCounts,
            deduplicateCounts: null,
            deduplicateProvenanceCounts: null);
        var pass1Request = new SessionPassRequest(1, sourceStore, entrySource, configuration);
        var pass1Result = _passEngine.ExecutePass(pass1Request, pass1Bridge);

        string? pass1Listing = null;
        if (_listingRenderer is not null
            && (configuration.Switches.IsEnabled(SessionSwitchId.ListInPass1)
                || pass1Bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ListInPass1)))
        {
            pass1Listing = _listingRenderer.Render(
                configuration.Credits,
                passNumber: 1,
                pass1Result.ListingRows,
                pass1Bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ListAddressesWithoutObject),
                pass1Bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ExpandTabsInListing));
        }

        if (pass1Bridge.AbortedByBatchStop)
        {
            return new AssemblySessionResult(
                sourceObject: null,
                symbols: SortSymbols(pass1Result.PassState.Symbols),
                diagnostics: diagnostics,
                provenanceDiagnostics: provenanceDiagnostics,
                finalSwitches: pass1Bridge.CurrentSwitches,
                pass1Listing: pass1Listing,
                pass2Listing: null,
                abortedByBatchStop: true);
        }

        // Pass 2 (restarts $SW overrides from configuration so $SW replays deterministically;
        // folds cross-pass duplicates with identical Location, Code, and Message)
        var pass2Bridge = new RuntimeBridge(
            configuration.Switches,
            port,
            diagnostics,
            provenanceDiagnostics,
            recordCounts: null,
            recordProvenanceCounts: null,
            deduplicateCounts: pass1DiagnosticCounts,
            deduplicateProvenanceCounts: pass1ProvenanceCounts);
        var pass2Request = new SessionPassRequest(2, sourceStore, entrySource, configuration, pass1Result.PassState);
        var pass2Result = _passEngine.ExecutePass(pass2Request, pass2Bridge);

        string? pass2Listing = null;
        if (_listingRenderer is not null)
        {
            pass2Listing = _listingRenderer.Render(
                configuration.Credits,
                passNumber: 2,
                pass2Result.ListingRows,
                pass2Bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ListAddressesWithoutObject),
                pass2Bridge.CurrentSwitches.IsEnabled(SessionSwitchId.ExpandTabsInListing));
        }

        if (pass2Bridge.AbortedByBatchStop)
        {
            return new AssemblySessionResult(
                sourceObject: null,
                symbols: SortSymbols(pass2Result.PassState.Symbols),
                diagnostics: diagnostics,
                provenanceDiagnostics: provenanceDiagnostics,
                finalSwitches: pass2Bridge.CurrentSwitches,
                pass1Listing: pass1Listing,
                pass2Listing: pass2Listing,
                abortedByBatchStop: true);
        }

        // Post-pass undefined-symbol diagnostics (called after defining passes complete; OHM-0012)
        var undefinedDiagnostics = _passEngine.CollectUndefinedDiagnostics(pass1Result.PassState, pass2Result.PassState);
        foreach (var diagnostic in undefinedDiagnostics)
        {
            pass2Bridge.ReportDiagnostic(diagnostic);
            if (pass2Bridge.AbortedByBatchStop)
            {
                break;
            }
        }

        // Post-pass phase check (gated by L switch; OFF disables phase checking per design §6 / OHM-0012)
        if (!pass2Bridge.AbortedByBatchStop
            && pass2Bridge.CurrentSwitches.IsEnabled(SessionSwitchId.CheckUndefinedInLabelDefinitions))
        {
            var phaseDiagnostics = _passEngine.CheckPhase(pass1Result.PassState, pass2Result.PassState);
            foreach (var diagnostic in phaseDiagnostics)
            {
                pass2Bridge.ReportDiagnostic(diagnostic);
                if (pass2Bridge.AbortedByBatchStop)
                {
                    break;
                }
            }
        }

        var succeeded = !pass2Bridge.AbortedByBatchStop && diagnostics.All(d => d.IsWarning);
        return new AssemblySessionResult(
            sourceObject: succeeded ? pass2Result.SourceObject : null,
            symbols: SortSymbols(pass2Result.PassState.Symbols),
            diagnostics: diagnostics,
            provenanceDiagnostics: provenanceDiagnostics,
            finalSwitches: pass2Bridge.CurrentSwitches,
            pass1Listing: pass1Listing,
            pass2Listing: pass2Listing,
            abortedByBatchStop: pass2Bridge.AbortedByBatchStop);
    }

    /// <inheritdoc />
    public bool ConfirmSave(
        string targetName,
        AssemblySessionConfiguration configuration,
        IInteractivePort? interactivePort = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        ArgumentNullException.ThrowIfNull(configuration);

        if (!configuration.Switches.IsEnabled(SessionSwitchId.ConfirmBeforeSave))
        {
            return true;
        }

        var port = interactivePort ?? new InteractivePort(configuration.NoResponseMode);
        return port.Request(InteractivePrompt.ForConfirmBeforeSave(targetName));
    }

    private static IReadOnlyList<SessionSymbolSnapshot> SortSymbols(IReadOnlyList<SessionSymbolSnapshot> symbols)
    {
        if (symbols.Count <= 1)
        {
            return symbols;
        }

        var copy = symbols.ToArray();
        Array.Sort(copy, static (left, right) => StringComparer.Ordinal.Compare(left.Name, right.Name));
        return copy;
    }

    private sealed class RuntimeBridge : ISessionRuntimeBridge
    {
        private readonly IInteractivePort _interactivePort;
        private readonly List<Diagnostic> _diagnostics;
        private readonly List<ProvenanceDiagnostic> _provenanceDiagnostics;
        private readonly Dictionary<Diagnostic, int>? _recordCounts;
        private readonly Dictionary<Diagnostic, int>? _recordProvenanceCounts;
        private readonly Dictionary<Diagnostic, int>? _deduplicateCounts;
        private readonly Dictionary<Diagnostic, int>? _deduplicateProvenanceCounts;

        public RuntimeBridge(
            SessionSwitchSet initialSwitches,
            IInteractivePort interactivePort,
            List<Diagnostic> diagnostics,
            List<ProvenanceDiagnostic> provenanceDiagnostics,
            Dictionary<Diagnostic, int>? recordCounts,
            Dictionary<Diagnostic, int>? recordProvenanceCounts,
            Dictionary<Diagnostic, int>? deduplicateCounts,
            Dictionary<Diagnostic, int>? deduplicateProvenanceCounts)
        {
            CurrentSwitches = initialSwitches;
            _interactivePort = interactivePort;
            _diagnostics = diagnostics;
            _provenanceDiagnostics = provenanceDiagnostics;
            _recordCounts = recordCounts;
            _recordProvenanceCounts = recordProvenanceCounts;
            _deduplicateCounts = deduplicateCounts;
            _deduplicateProvenanceCounts = deduplicateProvenanceCounts;
        }

        public SessionSwitchSet CurrentSwitches { get; private set; }

        public bool AbortedByBatchStop { get; private set; }

        public bool TryApplySourceSwitches(string operandText)
        {
            ArgumentNullException.ThrowIfNull(operandText);

            if (!CurrentSwitches.TryApplySourceDirective(operandText, out var updated))
            {
                return false;
            }

            CurrentSwitches = updated;
            return true;
        }

        public void ReportDiagnostic(Diagnostic diagnostic, LineProvenance? provenance = null)
        {
            if (!diagnostic.IsValid)
            {
                throw new ArgumentException("A reported diagnostic must be valid.", nameof(diagnostic));
            }

            var hasValidProvenance = provenance is not null && provenance.IsValid;

            if (_deduplicateCounts is not null
                && _deduplicateCounts.TryGetValue(diagnostic, out var remaining)
                && remaining > 0)
            {
                _deduplicateCounts[diagnostic] = remaining - 1;

                if (hasValidProvenance)
                {
                    if (_deduplicateProvenanceCounts is not null
                        && _deduplicateProvenanceCounts.TryGetValue(diagnostic, out var provenanceRemaining)
                        && provenanceRemaining > 0)
                    {
                        _deduplicateProvenanceCounts[diagnostic] = provenanceRemaining - 1;
                    }
                    else
                    {
                        _provenanceDiagnostics.Add(ProvenanceDiagnostic.FromParts(diagnostic, provenance!));
                    }
                }

                return;
            }

            _diagnostics.Add(diagnostic);
            if (_recordCounts is not null)
            {
                _recordCounts.TryGetValue(diagnostic, out var count);
                _recordCounts[diagnostic] = count + 1;
            }

            if (hasValidProvenance)
            {
                _provenanceDiagnostics.Add(ProvenanceDiagnostic.FromParts(diagnostic, provenance!));
                if (_recordProvenanceCounts is not null)
                {
                    _recordProvenanceCounts.TryGetValue(diagnostic, out var provenanceCount);
                    _recordProvenanceCounts[diagnostic] = provenanceCount + 1;
                }
            }

            if (!diagnostic.IsWarning && !AbortedByBatchStop && CurrentSwitches.IsEnabled(SessionSwitchId.StopBatchOnError))
            {
                var prompt = InteractivePrompt.ForBatchErrorStop(
                    string.Concat("Stop batch assembly after ", diagnostic.Code.Value, ": ", diagnostic.Message),
                    diagnostic.Location);

                if (_interactivePort.Request(prompt))
                {
                    AbortedByBatchStop = true;
                }
            }
        }

        public bool RequestHitKey(string? message = null, SourceLocation? location = null)
        {
            return _interactivePort.Request(InteractivePrompt.ForHitKey(message, location));
        }
    }
}
