namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One word of an encoding rule (E2): a fixed bit width, the named fields composed into it (E1), and an optional state condition gating its presence (E4).</summary>
public sealed class EncodingWord : IEquatable<EncodingWord>
{
    private readonly EncodingField[] _fields;

    public EncodingWord(int widthBits, IReadOnlyList<EncodingField> fields, StateCondition? whenState)
    {
        ArgumentNullException.ThrowIfNull(fields);

        WidthBits = widthBits;
        WhenState = whenState;
        _fields = CopyOf(fields);
    }

    public int WidthBits { get; }

    public IReadOnlyList<EncodingField> Fields => _fields;

    public StateCondition? WhenState { get; }

    public bool IsValid
    {
        get
        {
            if (WidthBits <= 0 || WidthBits % 8 != 0 || (WhenState is not null && !WhenState.IsValid))
            {
                return false;
            }

            for (var index = 0; index < _fields.Length; index++)
            {
                var candidate = _fields[index];
                if (candidate is null || !candidate.IsValid || candidate.BitOffset + candidate.BitWidth > WidthBits)
                {
                    return false;
                }

                for (var earlier = 0; earlier < index; earlier++)
                {
                    if (string.Equals(_fields[earlier].Name, candidate.Name, StringComparison.Ordinal)
                        || Overlaps(_fields[earlier], candidate))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>The bytes this word occupies when present. Widths are byte multiples by validation.</summary>
    public int SizeBytes => WidthBits <= 0 ? 0 : WidthBits / 8;

    /// <summary>Whether this word is emitted under the given assembler state.</summary>
    public bool IsPresentIn(CpuAssemblyState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return WhenState is null || state.Satisfies(WhenState);
    }

    public bool Equals(EncodingWord? other)
    {
        if (other is null || WidthBits != other.WidthBits || _fields.Length != other._fields.Length)
        {
            return false;
        }

        if (WhenState is null != (other.WhenState is null))
        {
            return false;
        }

        if (WhenState is not null && !WhenState.Equals(other.WhenState))
        {
            return false;
        }

        for (var index = 0; index < _fields.Length; index++)
        {
            if (!_fields[index].Equals(other._fields[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is EncodingWord other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(WidthBits);
        hash.Add(WhenState);
        for (var index = 0; index < _fields.Length; index++)
        {
            hash.Add(_fields[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(EncodingWord? left, EncodingWord? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(EncodingWord? left, EncodingWord? right) => !(left == right);

    private static bool Overlaps(EncodingField left, EncodingField right) =>
        left.BitOffset < right.BitOffset + right.BitWidth && right.BitOffset < left.BitOffset + left.BitWidth;

    private static EncodingField[] CopyOf(IReadOnlyList<EncodingField> source)
    {
        var copy = new EncodingField[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
