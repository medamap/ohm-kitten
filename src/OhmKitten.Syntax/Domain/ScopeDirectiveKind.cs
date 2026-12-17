namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The two module-linkage directive heads framed by the Syntax side (design
/// §2.1 R1 owns the frame; scope meaning belongs to Symbols, §2.1 R2).
/// PUBLIC names this module exports, EXTRN names it imports; cross-module
/// matching belongs to the Linker ticket.
/// </summary>
public enum ScopeDirectiveKind
{
    Public,
    Extern
}
