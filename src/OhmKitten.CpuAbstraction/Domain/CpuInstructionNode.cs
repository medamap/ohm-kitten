namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One CPU instruction node: a resolved-pack instruction reference plus unresolved operands and the source spelling for diagnostics.</summary>
public sealed class CpuInstructionNode : IEquatable<CpuInstructionNode>
{
    private readonly CpuOperand[] _operands;
    private readonly string? _sourceText;

    public CpuInstructionNode(InstructionReference reference, IReadOnlyList<CpuOperand> operands, string sourceText)
    {
        ArgumentNullException.ThrowIfNull(operands);
        ArgumentNullException.ThrowIfNull(sourceText);

        Reference = reference;
        _sourceText = sourceText;
        _operands = CopyOf(operands);
    }

    public InstructionReference Reference { get; }

    public IReadOnlyList<CpuOperand> Operands => _operands;

    public string SourceText => _sourceText ?? string.Empty;

    public bool IsValid
    {
        get
        {
            if (!Reference.IsValid || string.IsNullOrWhiteSpace(_sourceText))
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

            return true;
        }
    }

    public bool Equals(CpuInstructionNode? other)
    {
        if (other is null
            || !Reference.Equals(other.Reference)
            || !string.Equals(_sourceText, other._sourceText, StringComparison.Ordinal)
            || _operands.Length != other._operands.Length)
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

    public override bool Equals(object? obj) => obj is CpuInstructionNode other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Reference);
        hash.Add(_sourceText);
        for (var index = 0; index < _operands.Length; index++)
        {
            hash.Add(_operands[index]);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(CpuInstructionNode? left, CpuInstructionNode? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuInstructionNode? left, CpuInstructionNode? right) => !(left == right);

    private static CpuOperand[] CopyOf(IReadOnlyList<CpuOperand> source)
    {
        var copy = new CpuOperand[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
