namespace OhmKitten.Common.Domain;

/// <summary>Link-time constraints on the start of a named group of segments.</summary>
public sealed record NamespacePlacement
{
    public NamespacePlacement(string name, Address? origin = null, int alignment = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(alignment, 1);
        Name = name;
        Origin = origin;
        Alignment = alignment;
    }

    public string Name { get; }
    public Address? Origin { get; }
    public int Alignment { get; }

    public static IReadOnlyList<NamespacePlacement> Snapshot(IEnumerable<NamespacePlacement> placements)
    {
        ArgumentNullException.ThrowIfNull(placements);
        var byName = new SortedDictionary<string, NamespacePlacement>(StringComparer.Ordinal);
        foreach (var placement in placements)
        {
            ArgumentNullException.ThrowIfNull(placement);
            byName.Add(placement.Name, placement);
        }

        return Array.AsReadOnly(byName.Values.ToArray());
    }
}
