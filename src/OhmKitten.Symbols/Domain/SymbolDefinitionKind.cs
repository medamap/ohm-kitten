namespace OhmKitten.Symbols.Domain;

/// <summary>
/// How one symbol binding was introduced. The kind drives the redefinition
/// rules (design §2.1 R2): an EQU binding cannot be redefined, an ASET
/// binding can, and redefining with the same value is allowed as the
/// same-value exception.
/// </summary>
public enum SymbolDefinitionKind
{
    /// <summary>Unset; never valid in a definition.</summary>
    None,

    /// <summary>A label definition (a line-head symbol binding).</summary>
    Label,

    /// <summary>An EQU constant definition.</summary>
    Equ,

    /// <summary>An ASET assignable definition.</summary>
    Aset
}
