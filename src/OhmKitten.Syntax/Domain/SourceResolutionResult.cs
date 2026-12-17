using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The outcome of resolving one $INCLUDE/$CHAIN against a source store: the
/// resolved text on success, or at least one diagnostic on failure. Failures
/// (usage violations, missing names) travel as OHM-CMD-001 diagnostics in
/// emission order (design §8.1), not as errors or exceptions.
/// </summary>
public sealed record SourceResolutionResult
{
    private SourceResolutionResult(bool success, string resolvedText, IReadOnlyList<Diagnostic> diagnostics)
    {
        Success = success;
        ResolvedText = resolvedText;
        Diagnostics = diagnostics;
    }

    /// <summary>True when the source name resolved to text.</summary>
    public bool Success { get; }

    /// <summary>The resolved source text; empty when resolution failed.</summary>
    public string ResolvedText { get; }

    /// <summary>The diagnostics in emission order; never null, possibly empty.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    public bool HasDiagnostics => Diagnostics.Count != 0;

    /// <summary>Returns false for a missing result; every constructed result is valid.</summary>
    public bool IsValid =>
        ResolvedText is not null
        && Diagnostics is not null
        && (Success || Diagnostics.Count != 0);

    /// <summary>Creates one successful resolution from its text.</summary>
    /// <param name="resolvedText">The resolved source text; must not be null.</param>
    public static SourceResolutionResult FromText(string resolvedText)
    {
        ArgumentNullException.ThrowIfNull(resolvedText);

        return new SourceResolutionResult(true, resolvedText, Array.Empty<Diagnostic>());
    }

    /// <summary>Creates one failed resolution from its diagnostics.</summary>
    /// <param name="diagnostics">
    /// The failure diagnostics in emission order; must not be null or empty.
    /// </param>
    public static SourceResolutionResult FromFailure(IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);

        if (diagnostics.Count == 0)
        {
            throw new ArgumentException("A failed resolution requires at least one diagnostic.", nameof(diagnostics));
        }

        return new SourceResolutionResult(false, string.Empty, diagnostics);
    }
}
