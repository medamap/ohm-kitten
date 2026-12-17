namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Automatic boundary values for one unsigned field: its minimum, its maximum, and one outside. Pure and deterministic; the corpus boundary suite pins the same sets in checked-in cases.</summary>
internal static class BoundaryValues
{
    internal static IReadOnlyList<(string Slot, uint Value)> ForWidth(int bits)
    {
        if (bits < 1 || bits > 31)
        {
            throw new ArgumentOutOfRangeException(nameof(bits), "Boundary widths run 1 to 31 bits.");
        }

        var max = (1u << bits) - 1u;
        return new[]
        {
            ("min", 0u),
            ("max", max),
            ("max-plus-1", max + 1u),
        };
    }
}
