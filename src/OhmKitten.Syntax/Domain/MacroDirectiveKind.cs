namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The macro-directive heads owned by the Syntax responsibility (design
/// §2.1 R1): MACRO opens a named definition, ENDM closes a definition or a
/// repeat block, REPT opens a counted repeat block, EXITM ends the innermost
/// macro-or-repeat scope during expansion.
/// </summary>
public enum MacroDirectiveKind
{
    Macro,
    Endm,
    Rept,
    Exitm
}
