namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Where one named encoding field takes its value from (E1 field composition, E4 state reference).</summary>
public enum FieldValueSourceKind
{
    /// <summary>Fixed bits written into the field.</summary>
    Fixed = 0,

    /// <summary>Converted from one operand position of the instruction.</summary>
    Operand = 1,

    /// <summary>Read from one assembler state variable (E4).</summary>
    State = 2,
}
