namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One instruction's encoding rule (E1+E2+E4): an ordered word sequence whose total size is a pure function of the assembler state. The pass-1 size query and the pass-2 emission must agree with <see cref="GetSizeBytes"/>; that agreement is the size invariant the encoder contracts restate.</summary>
public sealed class EncodingRule : IEquatable<EncodingRule>
{
    private readonly EncodingWord[] _words;

    public EncodingRule(IReadOnlyList<EncodingWord> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        _words = CopyOf(words);
    }

    public IReadOnlyList<EncodingWord> Words => _words;

    public bool IsValid
    {
        get
        {
            if (_words.Length == 0)
            {
                return false;
            }

            for (var index = 0; index < _words.Length; index++)
            {
                if (_words[index] is null || !_words[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Sums the present words' bytes under the given state. Pure and deterministic: size depends on the rule and the state only, never on symbol values.</summary>
    public int GetSizeBytes(CpuAssemblyState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var total = 0;
        for (var index = 0; index < _words.Length; index++)
        {
            var word = _words[index];
            if (word is not null && word.IsPresentIn(state))
            {
                total += word.SizeBytes;
            }
        }

        return total;
    }

    public bool Equals(EncodingRule? other)
    {
        if (other is null || _words.Length != other._words.Length)
        {
            return false;
        }

        for (var index = 0; index < _words.Length; index++)
        {
            if (!_words[index].Equals(other._words[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is EncodingRule other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        for (var index = 0; index < _words.Length; index++)
        {
            hash.Add(_words[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(EncodingRule? left, EncodingRule? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(EncodingRule? left, EncodingRule? right) => !(left == right);

    private static EncodingWord[] CopyOf(IReadOnlyList<EncodingWord> source)
    {
        var copy = new EncodingWord[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
