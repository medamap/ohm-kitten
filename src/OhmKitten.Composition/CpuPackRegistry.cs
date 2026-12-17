using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.Composition;

/// <summary>Registry of resolved CPU definition packs loaded at composition time (addendum §2.2).</summary>
public interface ICpuPackRegistry
{
    /// <summary>Looks up a resolved pack by CPU identifier (ASCII case-insensitive).</summary>
    bool TryGet(string cpuId, out ResolvedCpuPack? pack);

    /// <summary>Returns all registered CPU identifiers in ordinal order.</summary>
    IReadOnlyList<string> RegisteredCpuIds { get; }
}

/// <summary>Immutable in-memory CPU pack registry.</summary>
public sealed class CpuPackRegistry : ICpuPackRegistry
{
    private readonly Dictionary<string, ResolvedCpuPack> _packs;
    private readonly string[] _ids;

    public CpuPackRegistry(IEnumerable<ResolvedCpuPack> packs)
    {
        ArgumentNullException.ThrowIfNull(packs);

        _packs = new Dictionary<string, ResolvedCpuPack>(StringComparer.Ordinal);
        foreach (var pack in packs)
        {
            ArgumentNullException.ThrowIfNull(pack);
            var key = NormalizeAsciiLower(pack.PackId.Value);
            if (!_packs.TryAdd(key, pack))
            {
                throw new ArgumentException($"Duplicate CPU pack id '{pack.PackId.Value}'.", nameof(packs));
            }
        }

        _ids = _packs.Keys.OrderBy(static k => k, StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> RegisteredCpuIds => _ids;

    public bool TryGet(string cpuId, out ResolvedCpuPack? pack)
    {
        if (string.IsNullOrWhiteSpace(cpuId))
        {
            pack = null;
            return false;
        }

        return _packs.TryGetValue(NormalizeAsciiLower(cpuId), out pack);
    }

    private static string NormalizeAsciiLower(string value)
    {
        var chars = value.Trim().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] >= 'A' && chars[i] <= 'Z')
            {
                chars[i] = (char)(chars[i] + ('a' - 'A'));
            }
        }

        return new string(chars);
    }
}
