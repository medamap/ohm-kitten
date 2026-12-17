namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The classified shape of one structured statement. IF and EF/ELSEIF split
/// into a block form (ending with THEN or a trailing colon substitute) and a
/// line form (with a same-line body); ELSE and bare EF are the plain else
/// branch in block (Else) or line (ElseLine) shape. Loops and braces
/// (<c>{</c>/<c>}</c> or <c>[</c>/<c>]</c>) open or close levels, EXIT marks
/// a loop exit for lowering, and FI/ENDIF closes an IF block. Documented per
/// the OHM-Z80 manual transcription (■構造化制御文; upgraded in OHM-0046).
/// </summary>
public enum StructuredStatementKind
{
    IfBlock,
    IfLine,
    ElseIfBlock,
    ElseIfLine,
    Else,
    ElseLine,
    EndIf,
    WhileLoop,
    UntilLoop,
    DoLoop,
    Exit,
    OpenBrace,
    CloseBrace
}
