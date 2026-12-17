using OhmKitten.AssemblerCore.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Orchestrates two-pass assembly (pass 1 / pass 2), cross-responsibility
/// hand-offs, diagnostic aggregation, and Q6 interactive port mediation
/// (design v1.0 §2.2, §8.1).
/// </summary>
public interface IAssemblySession
{
    /// <summary>Executes a complete two-pass assembly session over <paramref name="sourceStore"/>.</summary>
    AssemblySessionResult Execute(
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration configuration,
        IInteractivePort? interactivePort = null);

    /// <summary>Executes a complete two-pass assembly session over a named in-memory source set.</summary>
    AssemblySessionResult Execute(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssemblySessionConfiguration configuration,
        IInteractivePort? interactivePort = null);

    /// <summary>
    /// Mediates switch ? (ConfirmBeforeSave) through the Q6 interactive port.
    /// Returns true immediately when switch ? is disabled.
    /// </summary>
    bool ConfirmSave(
        string targetName,
        AssemblySessionConfiguration configuration,
        IInteractivePort? interactivePort = null);
}
