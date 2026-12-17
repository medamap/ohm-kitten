using OhmKitten.Common.Domain;

namespace OhmKitten.Symbols.Domain;

/// <summary>
/// The single-pass $BEGIN/$END pairing state machine behind OHM-CMD-002
/// (design §2.1 R2, refinements §A): one module open at a time, no nesting, at
/// most <see cref="ModuleLimits.MaxModules"/> modules per pass. The session
/// feeds $BEGIN/$END events in source order and calls
/// <see cref="CollectUnclosedModuleDiagnostics"/> once the defining pass is
/// complete; calling it mid-pass would flag a still-open module. A violation
/// keeps the previous state (the old open module on a nested $BEGIN, the
/// outside state on an over-limit $BEGIN), mirroring the symbol table.
/// Module identity is the provisional 1-based ordinal; the $BEGIN operand text
/// travels as an opaque name. This tracker is mutable session state for one
/// pass and is not thread-safe.
/// </summary>
public sealed class ModuleTracker
{
    private const string ModuleCommandCode = "OHM-CMD-002";
    private const string MissingBeginMessage = "Missing $BEGIN";
    private const string MissingEndMessage = "Missing $END";
    private const string TooManyModulesMessage = "Too many modules!";

    private string? _currentModuleName;
    private SourceLocation? _currentModuleLocation;
    private bool _isOpen;

    /// <summary>Gets how many modules opened cleanly so far.</summary>
    public int ModuleCount { get; private set; }

    /// <summary>Gets whether a module is currently open.</summary>
    public bool IsModuleOpen => _isOpen;

    /// <summary>Gets the open module ordinal (1-based); 0 when none is open.</summary>
    public int CurrentModuleIndex => IsModuleOpen ? ModuleCount : 0;

    /// <summary>Gets the open module name verbatim (possibly null or empty); null when none is open.</summary>
    public string? CurrentModuleName => IsModuleOpen ? _currentModuleName : null;

    /// <summary>Gets the open module $BEGIN position; null when none is open.</summary>
    public SourceLocation? CurrentModuleLocation => _currentModuleLocation;

    /// <summary>
    /// Records one $BEGIN event. A $BEGIN inside an open module reports
    /// Missing $END and keeps the old module open (provisional: no nesting);
    /// the 255th $BEGIN reports Too many modules! and stays outside.
    /// </summary>
    /// <param name="moduleName">The $BEGIN operand text verbatim; null or empty means anonymous.</param>
    /// <param name="location">The $BEGIN position, when known.</param>
    /// <returns>The diagnostics for this event; empty when clean.</returns>
    public IReadOnlyList<Diagnostic> OpenModule(string? moduleName, SourceLocation? location)
    {
        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A module position must be valid when supplied.", nameof(location));
        }

        if (IsModuleOpen)
        {
            return new[]
            {
                new Diagnostic(
                    Code(ModuleCommandCode),
                    location,
                    string.Concat(MissingEndMessage, ": a $BEGIN is already open."))
            };
        }

        if (ModuleCount >= ModuleLimits.MaxModules)
        {
            return new[]
            {
                new Diagnostic(
                    Code(ModuleCommandCode),
                    location,
                    string.Concat(TooManyModulesMessage, ": more than 254 modules are defined."))
            };
        }

        ModuleCount++;
        _currentModuleName = moduleName;
        _currentModuleLocation = location;
        _isOpen = true;
        return Array.Empty<Diagnostic>();
    }

    /// <summary>
    /// Records one $END event. An $END with no open module reports Missing
    /// $BEGIN; otherwise the open module closes cleanly.
    /// </summary>
    /// <param name="location">The $END position, when known.</param>
    /// <returns>The diagnostics for this event; empty when clean.</returns>
    public IReadOnlyList<Diagnostic> CloseModule(SourceLocation? location)
    {
        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A module position must be valid when supplied.", nameof(location));
        }

        if (!IsModuleOpen)
        {
            return new[]
            {
                new Diagnostic(
                    Code(ModuleCommandCode),
                    location,
                    string.Concat(MissingBeginMessage, ": no $BEGIN is open."))
            };
        }

        _currentModuleName = null;
        _currentModuleLocation = null;
        _isOpen = false;
        return Array.Empty<Diagnostic>();
    }

    /// <summary>
    /// Reports Missing $END at the open $BEGIN position when a module is still
    /// open; empty when balanced. The session calls this once the defining
    /// pass is complete.
    /// </summary>
    /// <returns>At most one diagnostic; empty when clean.</returns>
    public IReadOnlyList<Diagnostic> CollectUnclosedModuleDiagnostics()
    {
        if (!IsModuleOpen)
        {
            return Array.Empty<Diagnostic>();
        }

        return new[]
        {
            new Diagnostic(
                Code(ModuleCommandCode),
                _currentModuleLocation,
                string.Concat(MissingEndMessage, ": the last $BEGIN has no $END."))
        };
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
