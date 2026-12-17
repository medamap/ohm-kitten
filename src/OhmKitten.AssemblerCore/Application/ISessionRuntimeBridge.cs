using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Session-owned runtime mediator passed into each pass execution.
/// Centralizes $SW switch updates, diagnostic collection, B-switch batch-stop
/// prompts, and $HITKEY prompts through the session's Q6 interactive port.
/// </summary>
public interface ISessionRuntimeBridge
{
    /// <summary>Current effective switches (API override &gt; $SW &gt; default).</summary>
    SessionSwitchSet CurrentSwitches { get; }

    /// <summary>True once the interactive port answered "stop" to a B-switch prompt.</summary>
    bool AbortedByBatchStop { get; }

    /// <summary>Applies a source-level $SW operand string; returns false if malformed.</summary>
    bool TryApplySourceSwitches(string operandText);

    /// <summary>Records a diagnostic and, when switch B is enabled, queries the interactive port for batch stop.</summary>
    void ReportDiagnostic(Diagnostic diagnostic, LineProvenance? provenance = null);

    /// <summary>Mediates a $HITKEY directive through the interactive port.</summary>
    bool RequestHitKey(string? message = null, SourceLocation? location = null);
}
