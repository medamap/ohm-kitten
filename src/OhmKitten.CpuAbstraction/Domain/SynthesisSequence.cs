namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>An extended instruction's synthesis sequence (E5, the generalization of the refinements §C flow): a non-empty ordered instruction-step list plus a pack-defined effect note (such as the manual legend kinds). Reference existence, arity, and cycle-freedom are loader checks.</summary>
public sealed class SynthesisSequence : IEquatable<SynthesisSequence>
{
    private readonly SynthesisStep[] _steps;
    private readonly string? _effectNote;

    public SynthesisSequence(IReadOnlyList<SynthesisStep> steps, string effectNote)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(effectNote);

        _steps = CopyOf(steps);
        _effectNote = effectNote;
    }

    public IReadOnlyList<SynthesisStep> Steps => _steps;

    /// <summary>Pack-defined effect classification (for Z80, the manual legend kinds); opaque to the core.</summary>
    public string EffectNote => _effectNote ?? string.Empty;

    public bool IsValid
    {
        get
        {
            if (_steps.Length == 0 || string.IsNullOrWhiteSpace(_effectNote))
            {
                return false;
            }

            for (var index = 0; index < _steps.Length; index++)
            {
                if (_steps[index] is null || !_steps[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(SynthesisSequence? other)
    {
        if (other is null
            || !string.Equals(_effectNote, other._effectNote, StringComparison.Ordinal)
            || _steps.Length != other._steps.Length)
        {
            return false;
        }

        for (var index = 0; index < _steps.Length; index++)
        {
            if (!_steps[index].Equals(other._steps[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is SynthesisSequence other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(_effectNote);
        for (var index = 0; index < _steps.Length; index++)
        {
            hash.Add(_steps[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(SynthesisSequence? left, SynthesisSequence? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(SynthesisSequence? left, SynthesisSequence? right) => !(left == right);

    private static SynthesisStep[] CopyOf(IReadOnlyList<SynthesisStep> source)
    {
        var copy = new SynthesisStep[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
