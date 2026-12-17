namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One named set of verified packs a session assembles from. Membership takes <see cref="VerifiedCpuPack"/> only, so an unverified pack cannot be bundled by construction.</summary>
public sealed class CpuPackBundle
{
    private readonly VerifiedCpuPack[] _packs;
    private readonly string? _name;

    private CpuPackBundle(string name, VerifiedCpuPack[] packs)
    {
        _name = name;
        _packs = packs;
    }

    public string Name => _name ?? string.Empty;

    public IReadOnlyList<VerifiedCpuPack> Packs => _packs;

    public static CpuPackBundle Create(string name, IReadOnlyList<VerifiedCpuPack> packs)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(packs);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A pack bundle name must not be empty.", nameof(name));
        }

        var copy = new VerifiedCpuPack[packs.Count];
        for (var index = 0; index < packs.Count; index++)
        {
            var pack = packs[index];
            if (pack is null)
            {
                throw new ArgumentException("A pack bundle cannot hold a null pack.", nameof(packs));
            }

            copy[index] = pack;
        }

        return new CpuPackBundle(name, copy);
    }

    /// <summary>Finds a bundled pack by exact pack identifier.</summary>
    public bool TryFind(CpuPackId packId, out VerifiedCpuPack? pack)
    {
        for (var index = 0; index < _packs.Length; index++)
        {
            if (_packs[index].Pack.PackId.Equals(packId))
            {
                pack = _packs[index];
                return true;
            }
        }

        pack = null;
        return false;
    }
}
