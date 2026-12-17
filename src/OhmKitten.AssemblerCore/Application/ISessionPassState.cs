namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Opaque per-pass state produced by <see cref="ISessionPassEngine"/>.
/// Keeps symbol-table internals decoupled from <see cref="AssemblySession"/>
/// while exposing deterministic symbol snapshots.
/// </summary>
public interface ISessionPassState
{
    /// <summary>1 for pass 1, 2 for pass 2.</summary>
    int PassNumber { get; }

    /// <summary>Defined symbols captured during this pass, sorted by ordinal name.</summary>
    IReadOnlyList<SessionSymbolSnapshot> Symbols { get; }
}
