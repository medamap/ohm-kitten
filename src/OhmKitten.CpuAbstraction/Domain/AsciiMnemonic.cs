namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>ASCII-only mnemonic comparison for pack interpretation (design v1.0 §5.1: mnemonic matching uses its own ASCII table, never culture-sensitive comparison).</summary>
public static class AsciiMnemonic
{
    public static bool Equals(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (left.Length != right.Length)
        {
            return false;
        }

        for (var index = 0; index < left.Length; index++)
        {
            if (ToUpperAscii(left[index]) != ToUpperAscii(right[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Ordinal (case-exact) comparison for the K-switch-off path; nulls are rejected like <see cref="Equals"/>.</summary>
    public static bool EqualsExact(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return string.Equals(left, right, StringComparison.Ordinal);
    }

    public static int Compare(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        var length = left.Length < right.Length ? left.Length : right.Length;
        for (var index = 0; index < length; index++)
        {
            var comparison = ToUpperAscii(left[index]).CompareTo(ToUpperAscii(right[index]));
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return left.Length.CompareTo(right.Length);
    }

    private static char ToUpperAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;
}
