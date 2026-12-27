using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Presentation;

internal sealed class AssemblerFacade : IAssemblerFacade
{
    internal const string DefaultCpuId = "z80";

    private static readonly DiagnosticCode LinkerFailureFallbackCode = CreateCode("OHM-LNK-001");

    private readonly IAssemblySession _session;
    private readonly ISessionImagePlacer? _imagePlacer;

    public AssemblerFacade(
        IAssemblySession session,
        ISessionImagePlacer? imagePlacer = null)
    {
        ArgumentNullException.ThrowIfNull(session);

        _session = session;
        _imagePlacer = imagePlacer;
    }

    public Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources,
        string entrySource) =>
        AssembleToObject(sources, entrySource, configuration: null, interactivePort: null);

    public Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssemblySessionConfiguration? configuration,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        return AssembleToObject(
            NamedSourceSetStore.FromDictionary(sources),
            entrySource,
            configuration,
            interactivePort);
    }

    public Result<SourceObject> AssembleToObject(
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var effectiveConfig = configuration ?? new AssemblySessionConfiguration(DefaultCpuId);
        var sessionResult = _session.Execute(sourceStore, entrySource, effectiveConfig, interactivePort);

        if (sessionResult.Success && sessionResult.SourceObject is not null)
        {
            return Result<SourceObject>.Success(sessionResult.SourceObject);
        }

        if (sessionResult.Diagnostics.Any(d => !d.IsWarning))
        {
            var first = sessionResult.Diagnostics.First(d => !d.IsWarning);
            return Result<SourceObject>.Failure(new Error(first.Code.Value, first.Message));
        }

        if (sessionResult.AbortedByBatchStop)
        {
            return Result<SourceObject>.Failure(new Error(
                "ASM_BATCH_STOPPED",
                "Assembly was aborted by interactive batch stop."));
        }

        return Result<SourceObject>.Failure(new Error(
            "ASM_FAILED",
            "Assembly did not produce a source object."));
    }

    public AssemblyResult Assemble(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        return Assemble(
            NamedSourceSetStore.FromDictionary(sources),
            entrySource,
            configuration,
            interactivePort);
    }

    public AssemblyResult Assemble(
        string source,
        string entrySource = "main",
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        return Assemble(
            NamedSourceSetStore.FromSingleSource(entrySource, source),
            entrySource,
            configuration,
            interactivePort);
    }

    public AssemblyResult Assemble(
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrySource);

        var effectiveConfig = configuration ?? new AssemblySessionConfiguration(DefaultCpuId);
        var sessionResult = _session.Execute(sourceStore, entrySource, effectiveConfig, interactivePort);

        if (!sessionResult.Success || sessionResult.SourceObject is null)
        {
            return new AssemblyResult(
                placedImages: Array.Empty<PlacedImage>(),
                sourceObject: null,
                symbols: sessionResult.Symbols,
                diagnostics: sessionResult.Diagnostics,
                provenanceDiagnostics: sessionResult.ProvenanceDiagnostics,
                finalSwitches: sessionResult.FinalSwitches,
                listing: sessionResult.Pass2Listing,
                pass1Listing: sessionResult.Pass1Listing,
                abortedByBatchStop: sessionResult.AbortedByBatchStop);
        }

        var placement = _imagePlacer is not null
            ? _imagePlacer.Place(entrySource, sessionResult.SourceObject)
            : FallbackPlaceAbsoluteSegments(sessionResult.SourceObject);

        if (placement.IsFailure)
        {
            var diagnostics = new List<Diagnostic>(sessionResult.Diagnostics.Count + 1);
            diagnostics.AddRange(sessionResult.Diagnostics);
            diagnostics.Add(ToDiagnostic(placement.Error));

            return new AssemblyResult(
                placedImages: Array.Empty<PlacedImage>(),
                sourceObject: sessionResult.SourceObject,
                symbols: sessionResult.Symbols,
                diagnostics: diagnostics,
                provenanceDiagnostics: sessionResult.ProvenanceDiagnostics,
                finalSwitches: sessionResult.FinalSwitches,
                listing: sessionResult.Pass2Listing,
                pass1Listing: sessionResult.Pass1Listing,
                abortedByBatchStop: sessionResult.AbortedByBatchStop);
        }

        return new AssemblyResult(
            placedImages: placement.Value,
            sourceObject: sessionResult.SourceObject,
            symbols: sessionResult.Symbols,
            diagnostics: sessionResult.Diagnostics,
            provenanceDiagnostics: sessionResult.ProvenanceDiagnostics,
            finalSwitches: sessionResult.FinalSwitches,
            listing: sessionResult.Pass2Listing,
            pass1Listing: sessionResult.Pass1Listing,
            abortedByBatchStop: sessionResult.AbortedByBatchStop);
    }

    private static Result<IReadOnlyList<PlacedImage>> FallbackPlaceAbsoluteSegments(SourceObject sourceObject)
    {
        if (sourceObject.Fixups.Count > 0)
        {
            return Result<IReadOnlyList<PlacedImage>>.Failure(new Error(
                "OHM-LNK-002",
                "Unresolved fixups require a linker to place the image."));
        }

        var images = new List<PlacedImage>(sourceObject.Segments.Count);
        foreach (var segment in sourceObject.Segments)
        {
            if (segment.Placement.Kind != SegmentPlacementKind.Absolute || !segment.Placement.StartAddress.HasValue)
            {
                return Result<IReadOnlyList<PlacedImage>>.Failure(new Error(
                    "OHM-LNK-003",
                    "Non-absolute segments require a linker to place the image."));
            }

            if (segment.Length == 0)
            {
                continue;
            }

            images.Add(new PlacedImage(segment.Placement.StartAddress.Value, segment.Bytes.Span));
        }

        images.Sort(static (left, right) => left.StartAddress.Value.CompareTo(right.StartAddress.Value));
        return Result<IReadOnlyList<PlacedImage>>.Success(images);
    }

    private static Diagnostic ToDiagnostic(Error error)
    {
        if (DiagnosticCode.TryCreate(error.Code, out var code))
        {
            return new Diagnostic(code, location: null, error.Message);
        }

        return new Diagnostic(
            LinkerFailureFallbackCode,
            location: null,
            string.Concat("[", error.Code, "] ", error.Message));
    }

    private static DiagnosticCode CreateCode(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"Invalid diagnostic code '{value}'.");
        }

        return code;
    }
}
