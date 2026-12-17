using System.Collections.ObjectModel;

namespace OhmKitten.AssemblerCore.Domain;

/// <summary>An external symbol reference and the byte positions that use it.</summary>
public sealed class ExternalReference
{
    private readonly ReadOnlyCollection<SegmentPosition> _useSites;

    public ExternalReference(string name, IEnumerable<SegmentPosition>? useSites = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("An external symbol name must not be empty.", nameof(name));
        }

        var sites = useSites?.ToArray() ?? Array.Empty<SegmentPosition>();
        var uniqueSites = new HashSet<SegmentPosition>();
        foreach (var site in sites)
        {
            if (!site.IsValid)
            {
                throw new ArgumentException("External use sites must be valid segment positions.", nameof(useSites));
            }

            if (!uniqueSites.Add(site))
            {
                throw new ArgumentException("An external use site must not be listed more than once.", nameof(useSites));
            }
        }

        Name = name;
        _useSites = Array.AsReadOnly(sites);
    }

    public string Name { get; }

    public IReadOnlyList<SegmentPosition> UseSites => _useSites;
}
