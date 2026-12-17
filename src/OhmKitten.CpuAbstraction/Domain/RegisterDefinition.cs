namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One register of a pack: name, width, aliases, and encoding code value (addendum §2.1 static definition).</summary>
public sealed class RegisterDefinition : IEquatable<RegisterDefinition>
{
    private readonly string[] _aliases;

    public RegisterDefinition(string name, int widthBits, IReadOnlyList<string> aliases, int code)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(aliases);

        Name = name;
        WidthBits = widthBits;
        Code = code;
        _aliases = CopyOf(aliases);
    }

    public string Name { get; }

    public int WidthBits { get; }

    public IReadOnlyList<string> Aliases => _aliases;

    public int Code { get; }

    public bool IsValid
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name) || WidthBits <= 0)
            {
                return false;
            }

            for (var index = 0; index < _aliases.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(_aliases[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(RegisterDefinition? other)
    {
        if (other is null)
        {
            return false;
        }

        if (!string.Equals(Name, other.Name, StringComparison.Ordinal)
            || WidthBits != other.WidthBits
            || Code != other.Code
            || _aliases.Length != other._aliases.Length)
        {
            return false;
        }

        for (var index = 0; index < _aliases.Length; index++)
        {
            if (!string.Equals(_aliases[index], other._aliases[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is RegisterDefinition other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name);
        hash.Add(WidthBits);
        hash.Add(Code);
        for (var index = 0; index < _aliases.Length; index++)
        {
            hash.Add(_aliases[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(RegisterDefinition? left, RegisterDefinition? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(RegisterDefinition? left, RegisterDefinition? right) => !(left == right);

    private static string[] CopyOf(IReadOnlyList<string> source)
    {
        var copy = new string[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
