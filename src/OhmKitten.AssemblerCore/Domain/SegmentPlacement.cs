using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Domain;

public enum SegmentPlacementKind
{
    Unassigned,
    Absolute,
    Relocatable
}

/// <summary>Placement intent for a segment before or after link-time address assignment.</summary>
public sealed class SegmentPlacement
{
    private SegmentPlacement(
        SegmentPlacementKind kind,
        Address? startAddress,
        string? groupName,
        string? entryLabel,
        int? alignment)
    {
        Kind = kind;
        StartAddress = startAddress;
        GroupName = groupName;
        EntryLabel = entryLabel;
        Alignment = alignment;
    }

    public static SegmentPlacement Unassigned { get; } =
        new(SegmentPlacementKind.Unassigned, null, null, null, null);

    public SegmentPlacementKind Kind { get; }

    public Address? StartAddress { get; }

    public string? GroupName { get; }

    public string? EntryLabel { get; }

    public int? Alignment { get; }

    public static SegmentPlacement AtAddress(Address address) =>
        new(SegmentPlacementKind.Absolute, address, null, null, null);

    /// <summary>A relocatable group without a legacy ORG LABEL entry export.</summary>
    public static SegmentPlacement ForNamespace(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new SegmentPlacement(SegmentPlacementKind.Relocatable, null, name, null, 1);
    }

    public static SegmentPlacement Relocatable(string groupName, string entryLabel, int alignment)
    {
        if (string.IsNullOrWhiteSpace(groupName))
        {
            throw new ArgumentException("A relocation group name must not be empty.", nameof(groupName));
        }

        if (string.IsNullOrWhiteSpace(entryLabel))
        {
            throw new ArgumentException("A relocation entry label must not be empty.", nameof(entryLabel));
        }

        if (alignment < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(alignment), "Alignment must be a positive boundary.");
        }

        return new SegmentPlacement(SegmentPlacementKind.Relocatable, null, groupName, entryLabel, alignment);
    }
}
