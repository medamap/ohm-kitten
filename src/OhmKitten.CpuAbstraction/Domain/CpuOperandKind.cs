namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>What one unresolved instruction operand holds.</summary>
public enum CpuOperandKind
{
    /// <summary>A register name, resolved against the pack register table by the statement parser.</summary>
    Register = 0,

    /// <summary>A numeric literal with its spelling.</summary>
    Literal = 1,

    /// <summary>A symbolic reference left for the session to resolve.</summary>
    Symbol = 2,

    /// <summary>An expression kept as source text; parsing and evaluation belong to Syntax and the session.</summary>
    ExpressionText = 3,

    /// <summary>A condition code name.</summary>
    Condition = 4,
}
