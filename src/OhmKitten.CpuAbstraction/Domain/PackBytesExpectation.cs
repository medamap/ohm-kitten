namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One conformance case's byte expectation: either exact bytes or the undetermined mark (refinements §D.2: undetermined expectations ship unmarked-as-fixed, never guessed).</summary>
public sealed class PackBytesExpectation : IEquatable<PackBytesExpectation>
{
    private readonly byte[] _bytes;

    private PackBytesExpectation(bool undetermined, byte[] bytes)
    {
        IsUndetermined = undetermined;
        _bytes = bytes;
    }

    public bool IsUndetermined { get; }

    public IReadOnlyList<byte> Bytes => _bytes;

    /// <summary>Both forms are structurally valid, including empty exact bytes.</summary>
    public bool IsValid => true;

    /// <summary>The undetermined mark: run the case but skip byte comparison.</summary>
    public static PackBytesExpectation Undetermined() => new(true, Array.Empty<byte>());

    public static PackBytesExpectation Exact(IReadOnlyList<byte> bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        var copy = new byte[bytes.Count];
        for (var index = 0; index < bytes.Count; index++)
        {
            copy[index] = bytes[index];
        }

        return new PackBytesExpectation(false, copy);
    }

    public bool Equals(PackBytesExpectation? other)
    {
        if (other is null || IsUndetermined != other.IsUndetermined || _bytes.Length != other._bytes.Length)
        {
            return false;
        }

        for (var index = 0; index < _bytes.Length; index++)
        {
            if (_bytes[index] != other._bytes[index])
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is PackBytesExpectation other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(IsUndetermined);
        for (var index = 0; index < _bytes.Length; index++)
        {
            hash.Add(_bytes[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(PackBytesExpectation? left, PackBytesExpectation? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(PackBytesExpectation? left, PackBytesExpectation? right) => !(left == right);
}
