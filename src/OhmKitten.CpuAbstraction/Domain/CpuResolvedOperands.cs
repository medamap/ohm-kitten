namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>The session-resolved operand list parallel to one instruction node's operands: the encoder input.</summary>
public sealed class CpuResolvedOperands : IEquatable<CpuResolvedOperands>
{
    private readonly CpuResolvedOperand[] _operands;

    public CpuResolvedOperands(IReadOnlyList<CpuResolvedOperand> operands)
    {
        ArgumentNullException.ThrowIfNull(operands);

        _operands = CopyOf(operands);
    }

    public IReadOnlyList<CpuResolvedOperand> Operands => _operands;

    public bool IsValid
    {
        get
        {
            for (var index = 0; index < _operands.Length; index++)
            {
                if (_operands[index] is null || !_operands[index].IsValid)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public bool Equals(CpuResolvedOperands? other)
    {
        if (other is null || _operands.Length != other._operands.Length)
        {
            return false;
        }

        for (var index = 0; index < _operands.Length; index++)
        {
            if (!_operands[index].Equals(other._operands[index]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is CpuResolvedOperands other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        for (var index = 0; index < _operands.Length; index++)
        {
            hash.Add(_operands[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(CpuResolvedOperands? left, CpuResolvedOperands? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuResolvedOperands? left, CpuResolvedOperands? right) => !(left == right);

    private static CpuResolvedOperand[] CopyOf(IReadOnlyList<CpuResolvedOperand> source)
    {
        var copy = new CpuResolvedOperand[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
