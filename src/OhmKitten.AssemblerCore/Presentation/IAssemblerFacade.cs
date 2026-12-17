using OhmKitten.AssemblerCore.Application;
using OhmKitten.AssemblerCore.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Presentation;

/// <summary>
/// Public entry contract for the AssemblerCore application (design v1.0 §8.1).
/// Implementations are stateless and thread-safe; each call executes an isolated
/// two-pass session with no hot-start symbol carry-over (Q8).
/// </summary>
public interface IAssemblerFacade
{
    /// <summary>
    /// Assembles a named source set into an in-memory <see cref="SourceObject"/>
    /// using default session settings.
    /// </summary>
    /// <param name="sources">Named source text, including the entry source.</param>
    /// <param name="entrySource">Name of the source where assembly begins.</param>
    /// <returns>A structured result containing a source object or an error.</returns>
    Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources,
        string entrySource);

    /// <summary>
    /// Assembles a named source set into an in-memory <see cref="SourceObject"/>
    /// using the supplied session configuration and optional Q6 interactive port.
    /// </summary>
    Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssemblySessionConfiguration? configuration,
        IInteractivePort? interactivePort = null);

    /// <summary>
    /// Assembles sources supplied through <paramref name="sourceStore"/> into an
    /// in-memory <see cref="SourceObject"/> without linking.
    /// </summary>
    Result<SourceObject> AssembleToObject(
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null);

    /// <summary>
    /// Assembles a named source set into placed bytes, a <see cref="SourceObject"/>,
    /// symbol snapshot, optional listing, and structured diagnostics.
    /// </summary>
    AssemblyResult Assemble(
        IReadOnlyDictionary<string, string> sources,
        string entrySource,
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null);

    /// <summary>
    /// Assembles sources supplied through <paramref name="sourceStore"/> into placed bytes
    /// and structured diagnostics.
    /// </summary>
    AssemblyResult Assemble(
        ISourceStore sourceStore,
        string entrySource,
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null);

    /// <summary>
    /// Assembles a single dynamically generated source string directly in memory
    /// without temporary files (design v1.0 §8.1).
    /// </summary>
    AssemblyResult Assemble(
        string source,
        string entrySource = "main",
        AssemblySessionConfiguration? configuration = null,
        IInteractivePort? interactivePort = null);
}
