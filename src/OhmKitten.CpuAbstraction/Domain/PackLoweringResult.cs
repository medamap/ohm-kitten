using OhmKitten.Common.Domain;

namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// Outcome of lowering one structured condition: the condition-check plus
/// branch instruction sequence, the source statement's provenance chain every
/// step inherits as-is, and diagnostics. Each diagnostic also pairs with the
/// chain, so failures trace the original structured statement instead of
/// transient generated positions (OHM-0014).
/// </summary>
public sealed class PackLoweringResult
{
    private readonly CpuInstructionNode[] _steps;
    private readonly Diagnostic[] _diagnostics;
    private readonly ProvenanceDiagnostic[] _provenanceDiagnostics;

    public PackLoweringResult(IReadOnlyList<CpuInstructionNode> steps, LineProvenance provenance, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(diagnostics);

        if (!provenance.IsValid)
        {
            throw new ArgumentException("A lowering result requires a valid provenance chain.", nameof(provenance));
        }

        _steps = CopySteps(steps);
        Provenance = provenance;
        _diagnostics = CopyDiagnostics(diagnostics);
        _provenanceDiagnostics = Pair(diagnostics, provenance);
    }

    public IReadOnlyList<CpuInstructionNode> Steps => _steps;

    /// <summary>The source chain every lowered step, hidden branches included, inherits as-is.</summary>
    public LineProvenance Provenance { get; }

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>Each diagnostic paired with the source chain.</summary>
    public IReadOnlyList<ProvenanceDiagnostic> ProvenanceDiagnostics => _provenanceDiagnostics;

    private static CpuInstructionNode[] CopySteps(IReadOnlyList<CpuInstructionNode> source)
    {
        var copy = new CpuInstructionNode[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

    private static Diagnostic[] CopyDiagnostics(IReadOnlyList<Diagnostic> source)
    {
        var copy = new Diagnostic[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }

    private static ProvenanceDiagnostic[] Pair(IReadOnlyList<Diagnostic> diagnostics, LineProvenance provenance)
    {
        var paired = new ProvenanceDiagnostic[diagnostics.Count];
        for (var index = 0; index < diagnostics.Count; index++)
        {
            paired[index] = ProvenanceDiagnostic.FromParts(diagnostics[index], provenance);
        }

        return paired;
    }
}
