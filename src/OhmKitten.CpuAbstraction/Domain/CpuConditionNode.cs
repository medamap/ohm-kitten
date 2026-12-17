namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>
/// One node of the generic structured-condition tree the lowering contract
/// consumes: either a binary operator with two operands or a leaf term. The
/// session translates Syntax structured conditions into this pack-neutral form;
/// register, flag, and symbol names resolve inside lowering against the pack.
/// </summary>
public sealed class CpuConditionNode : IEquatable<CpuConditionNode>
{
    private readonly CpuConditionNode[] _operands;

    private CpuConditionNode(CpuConditionOperator? @operator, IReadOnlyList<CpuConditionNode> operands, CpuConditionTerm? term)
    {
        Operator = @operator;
        Term = term;
        _operands = CopyOf(operands);
    }

    public CpuConditionOperator? Operator { get; }

    public IReadOnlyList<CpuConditionNode> Operands => _operands;

    public CpuConditionTerm? Term { get; }

    public bool IsOperator => Operator.HasValue;

    public bool IsValid
    {
        get
        {
            if (IsOperator)
            {
                if (Term is not null || _operands.Length != 2)
                {
                    return false;
                }

                for (var index = 0; index < _operands.Length; index++)
                {
                    if (_operands[index] is null || !_operands[index].IsValid)
                    {
                        return false;
                    }
                }

                return Operator is CpuConditionOperator.Equal
                    or CpuConditionOperator.NotEqual
                    or CpuConditionOperator.Less
                    or CpuConditionOperator.LessOrEqual
                    or CpuConditionOperator.Greater
                    or CpuConditionOperator.GreaterOrEqual
                    or CpuConditionOperator.And
                    or CpuConditionOperator.Or;
            }

            return Term is not null && Term.IsValid && _operands.Length == 0;
        }
    }

    public static CpuConditionNode Operation(CpuConditionOperator @operator, CpuConditionNode left, CpuConditionNode right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new CpuConditionNode(@operator, new[] { left, right }, null);
    }

    public static CpuConditionNode Leaf(CpuConditionTerm term)
    {
        ArgumentNullException.ThrowIfNull(term);
        return new CpuConditionNode(null, Array.Empty<CpuConditionNode>(), term);
    }

    public bool Equals(CpuConditionNode? other)
    {
        if (other is null || Operator != other.Operator || _operands.Length != other._operands.Length)
        {
            return false;
        }

        if (Term is null != (other.Term is null))
        {
            return false;
        }

        if (Term is not null && !Term.Equals(other.Term))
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

    public override bool Equals(object? obj) => obj is CpuConditionNode other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Operator);
        hash.Add(Term);
        for (var index = 0; index < _operands.Length; index++)
        {
            hash.Add(_operands[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(CpuConditionNode? left, CpuConditionNode? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuConditionNode? left, CpuConditionNode? right) => !(left == right);

    private static CpuConditionNode[] CopyOf(IReadOnlyList<CpuConditionNode> source)
    {
        var copy = new CpuConditionNode[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
