namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One step of a synthesis sequence (E5): a target instruction reference plus the step arguments. The encoder re-encodes the sequence recursively; bytes are never written literally.</summary>
public sealed class SynthesisStep : IEquatable<SynthesisStep>
{
    private readonly SynthesisArgument[] _arguments;

    public SynthesisStep(InstructionReference target, IReadOnlyList<SynthesisArgument> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        Target = target;
        _arguments = CopyOf(arguments);
    }

    public InstructionReference Target { get; }

    public IReadOnlyList<SynthesisArgument> Arguments => _arguments;

    public bool IsValid
    {
        get
        {
            if (!Target.IsValid)
            {
                return false;
            }

            for (var index = 0; index < _arguments.Length; index++)
            {
                if (_arguments[index] is null || !_arguments[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(SynthesisStep? other)
    {
        if (other is null || !Target.Equals(other.Target) || _arguments.Length != other._arguments.Length)
        {
            return false;
        }

        for (var index = 0; index < _arguments.Length; index++)
        {
            if (!_arguments[index].Equals(other._arguments[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is SynthesisStep other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Target);
        for (var index = 0; index < _arguments.Length; index++)
        {
            hash.Add(_arguments[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(SynthesisStep? left, SynthesisStep? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(SynthesisStep? left, SynthesisStep? right) => !(left == right);

    private static SynthesisArgument[] CopyOf(IReadOnlyList<SynthesisArgument> source)
    {
        var copy = new SynthesisArgument[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
