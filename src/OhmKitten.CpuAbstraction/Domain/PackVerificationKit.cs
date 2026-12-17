namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One pack's verification kit (addendum §4): the bundled conformance cases, run in order.</summary>
public sealed class PackVerificationKit : IEquatable<PackVerificationKit>
{
    private readonly PackConformanceCase[] _cases;

    public PackVerificationKit(IReadOnlyList<PackConformanceCase> cases)
    {
        ArgumentNullException.ThrowIfNull(cases);

        _cases = CopyOf(cases);
    }

    public static PackVerificationKit Empty { get; } = new(Array.Empty<PackConformanceCase>());

    public IReadOnlyList<PackConformanceCase> Cases => _cases;

    public bool IsValid
    {
        get
        {
            for (var index = 0; index < _cases.Length; index++)
            {
                if (_cases[index] is null || !_cases[index].IsValid)
                {
                    return false;
                }

                for (var earlier = 0; earlier < index; earlier++)
                {
                    if (string.Equals(_cases[earlier].CaseId, _cases[index].CaseId, StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    public bool Equals(PackVerificationKit? other)
    {
        if (other is null || _cases.Length != other._cases.Length)
        {
            return false;
        }

        for (var index = 0; index < _cases.Length; index++)
        {
            if (!_cases[index].Equals(other._cases[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is PackVerificationKit other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        for (var index = 0; index < _cases.Length; index++)
        {
            hash.Add(_cases[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(PackVerificationKit? left, PackVerificationKit? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(PackVerificationKit? left, PackVerificationKit? right) => !(left == right);

    private static PackConformanceCase[] CopyOf(IReadOnlyList<PackConformanceCase> source)
    {
        var copy = new PackConformanceCase[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
