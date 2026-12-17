namespace OhmKitten.AssemblerCore.Application;

/// <summary>Structured-control branch policy toggled by $JMP / $JR / $JP.</summary>
public enum SessionBranchPolicy
{
    /// <summary>$JMP: prefer relative branch when in range, fall back to absolute.</summary>
    Auto = 0,

    /// <summary>$JR: force relative branch (error if out of range).</summary>
    Relative = 1,

    /// <summary>$JP: force absolute branch.</summary>
    Absolute = 2
}
