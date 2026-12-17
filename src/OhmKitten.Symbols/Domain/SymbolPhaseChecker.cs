using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// The pass-to-pass value comparison behind OHM-SYM-004 (design §2.1 R2):
/// each session pass fills its own <see cref="SymbolTable"/>, and the
/// session runs this pure check over the two snapshots. Label and EQU
/// bindings must replay the same value; a mismatch reports Phase error at
/// the second-pass definition position. ASET bindings are skipped
/// (provisional: mutability is their contract, and an unstable ASET still
/// surfaces through the label or EQU values derived from it), as are names
/// defined on one pass only (provisional: $IF1/$IF2 can legitimately split
/// the passes) and kind drift, which reports Phase error as well.
/// </summary>
public static class SymbolPhaseChecker
{
    private const string PhaseErrorCode = "OHM-SYM-004";
    private const string PhaseErrorMessage = "Phase error";

    /// <summary>Compares two pass snapshots for value drift.</summary>
    /// <param name="firstPass">The table filled by the first pass; never null.</param>
    /// <param name="secondPass">The table filled by the second pass; never null.</param>
    /// <returns>One diagnostic per drifted name, in name order; empty when clean.</returns>
    public static IReadOnlyList<Diagnostic> CheckPhase(SymbolTable firstPass, SymbolTable secondPass)
    {
        ArgumentNullException.ThrowIfNull(firstPass);
        ArgumentNullException.ThrowIfNull(secondPass);

        var secondEntries = secondPass.GetEntries();
        if (secondEntries.Count == 0)
        {
            return Array.Empty<Diagnostic>();
        }

        var firstEntries = firstPass.GetEntries();
        var firstByName = new Dictionary<string, SymbolEntry>(firstEntries.Count, StringComparer.Ordinal);
        foreach (var entry in firstEntries)
        {
            firstByName.Add(entry.Name, entry);
        }

        List<Diagnostic>? diagnostics = null;
        foreach (var second in secondEntries)
        {
            if (second.Kind == SymbolDefinitionKind.Aset)
            {
                continue;
            }

            if (!firstByName.TryGetValue(second.Name, out var first))
            {
                continue;
            }

            var drifted = first.Kind != second.Kind || first.Value != second.Value;
            if (!drifted)
            {
                continue;
            }

            var detail = first.Kind == second.Kind
                ? string.Concat("'", second.Name, "' changed value between passes.")
                : string.Concat("'", second.Name, "' changed kind between passes.");

            diagnostics ??= new List<Diagnostic>();
            diagnostics.Add(new Diagnostic(
                Code(PhaseErrorCode),
                second.DefinitionLocation,
                string.Concat(PhaseErrorMessage, ": ", detail)));
        }

        return diagnostics is null ? Array.Empty<Diagnostic>() : diagnostics;
    }

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }
}
