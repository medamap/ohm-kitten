namespace OhmKitten.Syntax.Domain;

/// <summary>
/// The $-command interpretation frame owned by the Syntax responsibility
/// (design §2.1 R1). Include and Chain resolve through the source store;
/// Sw and the List family carry their operand text for later stages; Begin
/// and End frame one module (pairing and counting belong to Symbols);
/// If/If1/If2/Else/Endif frame conditional assembly (pairing, condition
/// checks, and filtering belong to the conditional filter); commands attested
/// in the design documents but owned by later tickets stay Deferred; anything
/// else $-led stays Unknown without a diagnostic.
/// </summary>
public enum DollarCommandKind
{
    Include,
    Chain,
    Sw,
    List,
    Begin,
    End,
    If,
    If1,
    If2,
    Else,
    Endif,
    Deferred,
    Unknown
}
