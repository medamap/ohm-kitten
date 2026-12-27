using OhmKitten.Common.Domain;

namespace OhmKitten.Linker.Domain;

/// <summary>Immutable resolved link settings consumed by the linker.</summary>
/// <remarks>
/// This is the Linker's copy of the link-relevant option values (§2.4.2,
/// §6). It never names the Options assembly (§2.2 sibling separation);
/// the future session maps <c>Options.LinkOptions</c> onto this value.
/// </remarks>
public sealed class LinkRequest : IEquatable<LinkRequest>
{
    private readonly IReadOnlyList<string> _concatenationOrder;
    private readonly IReadOnlyList<NamespacePlacement> _placements = Array.Empty<NamespacePlacement>();

    public IReadOnlyList<NamespacePlacement> NamespacePlacements
    {
        get => _placements;
        init => _placements = NamespacePlacement.Snapshot(value);
    }

    public bool ForceTraditional { get; init; }

    public LinkRequest(
        LinkPlacementMode mode,
        string? firstSourceName = null,
        IEnumerable<string>? concatenationOrder = null,
        string? entryLabel = null,
        Address? entryAddress = null)
    {
        if (!Enum.IsDefined(typeof(LinkPlacementMode), mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown link placement mode.");
        }

        Mode = mode;
        FirstSourceName = ValidateOptionalName(firstSourceName, nameof(firstSourceName));
        EntryLabel = ValidateOptionalName(entryLabel, nameof(entryLabel));
        EntryAddress = entryAddress;

        var order = concatenationOrder?.Select((name, index) => ValidateRequiredName(name, $"{nameof(concatenationOrder)}[{index}]")).ToArray()
            ?? Array.Empty<string>();
        _concatenationOrder = Array.AsReadOnly(order);

        if (Mode == LinkPlacementMode.SingleOrgBase && FirstSourceName is null)
        {
            throw new ArgumentException("Link mode b requires a first source.", nameof(firstSourceName));
        }

        var hasEntryLabel = EntryLabel is not null;
        var hasEntryAddress = EntryAddress.HasValue;
        if (Mode == LinkPlacementMode.IgnoreAllOrg && hasEntryLabel == hasEntryAddress)
        {
            throw new ArgumentException("Link mode d requires exactly one of an entry label or address.", nameof(entryLabel));
        }
    }

    public LinkPlacementMode Mode { get; }

    public string? FirstSourceName { get; }

    public IReadOnlyList<string> ConcatenationOrder => _concatenationOrder;

    public string? EntryLabel { get; }

    public Address? EntryAddress { get; }

    public bool Equals(LinkRequest? other) =>
        other is not null
        && NamespacePlacements.SequenceEqual(other.NamespacePlacements)
        && ForceTraditional == other.ForceTraditional
        && Mode == other.Mode
        && string.Equals(FirstSourceName, other.FirstSourceName, StringComparison.Ordinal)
        && string.Equals(EntryLabel, other.EntryLabel, StringComparison.Ordinal)
        && Nullable.Equals(EntryAddress, other.EntryAddress)
        && _concatenationOrder.SequenceEqual(other._concatenationOrder, StringComparer.Ordinal);

    public override bool Equals(object? obj) => obj is LinkRequest other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Mode);
        hash.Add(ForceTraditional);
        foreach (var placement in NamespacePlacements)
        {
            hash.Add(placement);
        }

        hash.Add(FirstSourceName, StringComparer.Ordinal);
        hash.Add(EntryLabel, StringComparer.Ordinal);
        hash.Add(EntryAddress);

        foreach (var sourceName in _concatenationOrder)
        {
            hash.Add(sourceName, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(LinkRequest? left, LinkRequest? right) => Equals(left, right);

    public static bool operator !=(LinkRequest? left, LinkRequest? right) => !Equals(left, right);

    private static string? ValidateOptionalName(string? value, string parameterName)
    {
        if (value is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A provided name must not be empty.", parameterName);
        }

        return value;
    }

    private static string ValidateRequiredName(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A source name must not be empty.", parameterName);
        }

        return value;
    }
}
