using System.Globalization;
using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The macro definitions of one expansion run: names in, definitions out
/// (design §2.1 R1). Name matching is an ASCII-only case-insensitive
/// comparison (provisional, as with the mnemonic tables). A redefinition
/// silently replaces the entry and takes a fresh identifier (provisional: no
/// diagnostic attests macro redefinition). A violation keeps the previous
/// table, mirroring the symbol table. This table is mutable session state
/// for one run and is not thread-safe.
/// </summary>
public sealed class MacroTable
{
    private const string IllegalSymbolCode = "OHM-SYN-002";
    private const string IllegalSymbolMessage = "Illegal symbol";
    private const string MacroTableOverflowCode = "OHM-MAC-002";
    private const string MacroTableOverflowMessage = "ﾏｸﾛTBL overflow!";
    private const string MacroWorkOverflowMessage = "ﾏｸﾛﾜｰｸ overflow!";

    private readonly List<MacroDefinition> _definitions = new();
    private int _nextDefinitionId = 1;

    /// <summary>Gets how many distinct macro names are currently defined.</summary>
    public int Count => _definitions.Count;

    /// <summary>
    /// Defines one macro name. The name must pass the line-symbol spelling
    /// and must not collide with the directive heads or the $-command frame;
    /// the table holds at most <see cref="MacroLimits.MaxMacroDefinitions"/>
    /// distinct names and each body at most
    /// <see cref="MacroLimits.MaxMacroBodyLines"/> lines. A redefinition
    /// replaces the stored body, spelling, and header under a fresh
    /// identifier. Failures report without changing the table.
    /// </summary>
    /// <param name="name">The macro name exactly as defined; never null or blank.</param>
    /// <param name="bodyLines">The body lines in source order; must not be null.</param>
    /// <param name="headerLocation">The MACRO header position; must be valid.</param>
    /// <returns>The diagnostics for this event; empty when clean.</returns>
    public IReadOnlyList<Diagnostic> Define(
        string name,
        IReadOnlyList<LineNode> bodyLines,
        SourceLocation headerLocation)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A macro name must not be blank.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(bodyLines);

        if (!headerLocation.IsValid)
        {
            throw new ArgumentException("A macro definition requires a valid header location.", nameof(headerLocation));
        }

        if (!LineSymbolSyntax.TryValidate(name, out var symbolDetail))
        {
            return Single(
                IllegalSymbolCode,
                headerLocation,
                string.Concat(IllegalSymbolMessage, ": ", symbolDetail));
        }

        if (MacroMnemonic.TryParseDirective(name, out _))
        {
            return Single(
                IllegalSymbolCode,
                headerLocation,
                string.Concat(IllegalSymbolMessage, ": '", name, "' is a reserved directive name."));
        }

        if (name[0] == '$')
        {
            return Single(
                IllegalSymbolCode,
                headerLocation,
                string.Concat(IllegalSymbolMessage, ": '", name, "' collides with the $-command frame."));
        }

        if (bodyLines.Count > MacroLimits.MaxMacroBodyLines)
        {
            return Single(
                MacroTableOverflowCode,
                headerLocation,
                string.Concat(
                    MacroWorkOverflowMessage,
                    ": the body exceeds ",
                    MacroLimits.MaxMacroBodyLines.ToString(CultureInfo.InvariantCulture),
                    " lines."));
        }

        var slot = IndexOf(name);
        if (slot < 0 && _definitions.Count >= MacroLimits.MaxMacroDefinitions)
        {
            return Single(
                MacroTableOverflowCode,
                headerLocation,
                string.Concat(
                    MacroTableOverflowMessage,
                    ": more than ",
                    MacroLimits.MaxMacroDefinitions.ToString(CultureInfo.InvariantCulture),
                    " macros are defined."));
        }

        var definition = MacroDefinition.FromParts(
            new MacroDefinitionId(_nextDefinitionId),
            name,
            bodyLines,
            headerLocation);
        _nextDefinitionId++;

        if (slot < 0)
        {
            _definitions.Add(definition);
        }
        else
        {
            _definitions[slot] = definition;
        }

        return Array.Empty<Diagnostic>();
    }

    /// <summary>
    /// Looks one macro name up under the ASCII-only case-insensitive match.
    /// </summary>
    /// <param name="name">The name to look up; never null.</param>
    /// <param name="definition">The definition when known; otherwise null.</param>
    /// <returns>True when the name is defined.</returns>
    public bool TryGet(string name, out MacroDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(name);

        var slot = IndexOf(name);
        if (slot < 0)
        {
            definition = null;
            return false;
        }

        definition = _definitions[slot];
        return true;
    }

    /// <summary>
    /// Reserves one anonymous definition identifier for a repeat-block
    /// occurrence, so repeat iterations key macro-local labels distinctly.
    /// </summary>
    /// <returns>A fresh definition identifier.</returns>
    public MacroDefinitionId ReserveDefinitionId()
    {
        var reserved = new MacroDefinitionId(_nextDefinitionId);
        _nextDefinitionId++;
        return reserved;
    }

    private int IndexOf(string name)
    {
        for (var index = 0; index < _definitions.Count; index++)
        {
            if (EqualsAsciiIgnoreCase(_definitions[index].Name, name))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool EqualsAsciiIgnoreCase(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (var index = 0; index < left.Length; index++)
        {
            var first = left[index];
            if (first >= 'a' && first <= 'z')
            {
                first = (char)(first - ('a' - 'A'));
            }

            var second = right[index];
            if (second >= 'a' && second <= 'z')
            {
                second = (char)(second - ('a' - 'A'));
            }

            if (first != second)
            {
                return false;
            }
        }

        return true;
    }

    private static IReadOnlyList<Diagnostic> Single(string code, SourceLocation location, string message) =>
        new[] { new Diagnostic(Code(code), location, message) };

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }
}
