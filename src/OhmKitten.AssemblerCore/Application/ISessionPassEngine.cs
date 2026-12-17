using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Port executed by <see cref="AssemblySession"/> to run pass 1, pass 2,
/// undefined-symbol checks, and pass-to-pass phase checks without coupling
/// AssemblerCore to sibling responsibility internals or CPU specifics.
/// </summary>
public interface ISessionPassEngine
{
    /// <summary>Executes pass 1 or pass 2 over the source store.</summary>
    SessionPassExecutionResult ExecutePass(SessionPassRequest request, ISessionRuntimeBridge bridge);

    /// <summary>Collects undefined-symbol diagnostics (OHM-SYM-002) after defining passes complete.</summary>
    IReadOnlyList<Diagnostic> CollectUndefinedDiagnostics(ISessionPassState pass1State, ISessionPassState pass2State);

    /// <summary>Compares pass 1 and pass 2 symbol snapshots for phase drift (OHM-SYM-004).</summary>
    IReadOnlyList<Diagnostic> CheckPhase(ISessionPassState pass1State, ISessionPassState pass2State);
}
