namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Version of the CPU definition pack format itself, independent of any pack content version. Bumped only when the schema meaning changes.</summary>
public static class CpuPackFormatVersion
{
    /// <summary>The single pack format version this contract reads and writes.</summary>
    public const int Current = 1;
}
