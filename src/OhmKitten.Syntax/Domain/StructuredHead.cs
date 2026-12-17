namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The structured-statement head tokens framed by the Syntax responsibility
/// (design §2.1 R1 owns the syntax; branch lowering belongs to the CPU
/// plugin). IF opens a conditional, WHILE and UNTIL open pre-tested loops,
/// DO opens a counted or open-ended loop, EXIT marks a loop exit, EF/ELSEIF
/// and ELSE continue an IF block, FI/ENDIF closes one, and the braces
/// (<c>{</c>/<c>}</c> or substitute <c>[</c>/<c>]</c>) delimit loop and
/// anonymous blocks. All forms are Documented in the OHM-Z80 manual
/// transcription (■構造化制御文; upgraded from provisional in OHM-0046).
/// </summary>
public enum StructuredHead
{
    If,
    While,
    Until,
    Do,
    Exit,
    ElseIf,
    Else,
    EndIf,
    OpenBrace,
    CloseBrace
}
