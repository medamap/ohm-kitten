namespace OhmKitten.Syntax.Domain;

/// <summary>The common pseudo-instructions owned by the Syntax responsibility (design §2.1 R1).</summary>
public enum PseudoInstructionKind
{
    Org,
    Offset,
    Db,
    Dm,
    Dw,
    Ds,
    Equ,
    Aset,
    End,
    Namespace
}
