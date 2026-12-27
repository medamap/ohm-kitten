using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>Immutable outcome of one two-pass <see cref="AssemblySession"/> run.</summary>
public sealed class AssemblySessionResult
{
    private readonly SessionSymbolSnapshot[] _symbols;
    private readonly Diagnostic[] _diagnostics;
    private readonly ProvenanceDiagnostic[] _provenanceDiagnostics;

    public AssemblySessionResult(
        SourceObject? sourceObject,
        IReadOnlyList<SessionSymbolSnapshot> symbols,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyList<ProvenanceDiagnostic> provenanceDiagnostics,
        SessionSwitchSet finalSwitches,
        string? pass1Listing = null,
        string? pass2Listing = null,
        bool abortedByBatchStop = false)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(provenanceDiagnostics);
        ArgumentNullException.ThrowIfNull(finalSwitches);

        SourceObject = sourceObject;
        _symbols = symbols.ToArray();
        _diagnostics = diagnostics.ToArray();
        _provenanceDiagnostics = provenanceDiagnostics.ToArray();
        FinalSwitches = finalSwitches;
        Pass1Listing = pass1Listing;
        Pass2Listing = pass2Listing;
        AbortedByBatchStop = abortedByBatchStop;
    }

    public bool Success => !AbortedByBatchStop && _diagnostics.All(d => d.IsWarning) && SourceObject is not null;

    public SourceObject? SourceObject { get; }

    public IReadOnlyList<SessionSymbolSnapshot> Symbols => _symbols;

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public IReadOnlyList<ProvenanceDiagnostic> ProvenanceDiagnostics => _provenanceDiagnostics;

    public SessionSwitchSet FinalSwitches { get; }

    public string? Pass1Listing { get; }

    public string? Pass2Listing { get; }

    public bool AbortedByBatchStop { get; }
}
