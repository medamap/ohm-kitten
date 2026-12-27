using System.Collections.ObjectModel;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Presentation;

/// <summary>
/// Immutable, thread-safe outcome of an assembly operation through the public facade
/// (design v1.0 §8.1).
/// </summary>
public sealed class AssemblyResult
{
    private readonly ReadOnlyCollection<PlacedImage> _placedImages;
    private readonly ReadOnlyCollection<SessionSymbolSnapshot> _symbols;
    private readonly ReadOnlyCollection<Diagnostic> _diagnostics;
    private readonly ReadOnlyCollection<ProvenanceDiagnostic> _provenanceDiagnostics;

    public AssemblyResult(
        IReadOnlyList<PlacedImage> placedImages,
        SourceObject? sourceObject,
        IReadOnlyList<SessionSymbolSnapshot> symbols,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyList<ProvenanceDiagnostic> provenanceDiagnostics,
        SessionSwitchSet finalSwitches,
        string? listing = null,
        string? pass1Listing = null,
        bool abortedByBatchStop = false)
    {
        ArgumentNullException.ThrowIfNull(placedImages);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(provenanceDiagnostics);
        ArgumentNullException.ThrowIfNull(finalSwitches);

        var placedArray = placedImages.ToArray();
        if (placedArray.Any(static image => image is null))
        {
            throw new ArgumentException("Placed images must not contain null items.", nameof(placedImages));
        }

        _placedImages = Array.AsReadOnly(placedArray);
        SourceObject = sourceObject;
        _symbols = Array.AsReadOnly(symbols.ToArray());
        _diagnostics = Array.AsReadOnly(diagnostics.ToArray());
        _provenanceDiagnostics = Array.AsReadOnly(provenanceDiagnostics.ToArray());
        FinalSwitches = finalSwitches;
        Listing = listing;
        Pass1Listing = pass1Listing;
        AbortedByBatchStop = abortedByBatchStop;
    }

    /// <summary>True when assembly and image placement succeeded without errors or batch abort.</summary>
    public bool Success => !AbortedByBatchStop && _diagnostics.All(d => d.IsWarning) && SourceObject is not null;

    /// <summary>
    /// Bytes of the primary placed image (empty when failed or when no bytes were emitted).
    /// For multi-ORG split outputs, inspect <see cref="PlacedImages"/> for every address range.
    /// </summary>
    public ReadOnlyMemory<byte> Image =>
        Success && _placedImages.Count > 0 ? _placedImages[0].Bytes : ReadOnlyMemory<byte>.Empty;

    /// <summary>All placed images with their start addresses in ascending address order.</summary>
    public IReadOnlyList<PlacedImage> PlacedImages => _placedImages;

    /// <summary>The assembled <see cref="Domain.SourceObject"/> when assembly succeeded; otherwise null.</summary>
    public SourceObject? SourceObject { get; }

    /// <summary>Read-only, deterministically sorted snapshot of symbols from this call (stateless; Q8).</summary>
    public IReadOnlyList<SessionSymbolSnapshot> Symbols => _symbols;

    /// <summary>Pass-2 assembly listing text when a listing renderer is configured.</summary>
    public string? Listing { get; }

    /// <summary>Pass-1 assembly listing text when switch 1 (ListInPass1) was enabled.</summary>
    public string? Pass1Listing { get; }

    /// <summary>Diagnostics reported during assembly or placement.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>Diagnostics enriched with include/macro provenance when available.</summary>
    public IReadOnlyList<ProvenanceDiagnostic> ProvenanceDiagnostics => _provenanceDiagnostics;

    /// <summary>Final switch state after any in-source $SW directives.</summary>
    public SessionSwitchSet FinalSwitches { get; }

    /// <summary>True when assembly was halted via switch B (StopBatchOnError) through the interactive port.</summary>
    public bool AbortedByBatchStop { get; }
}
