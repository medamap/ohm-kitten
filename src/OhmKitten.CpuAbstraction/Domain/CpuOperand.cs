namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>One unresolved operand of a CPU instruction node: register, literal, symbol, expression text, or condition name. Only the active kind's payload is set.</summary>
public sealed class CpuOperand : IEquatable<CpuOperand>
{
    private readonly string? _text;

    private CpuOperand(CpuOperandKind kind, string? text, CpuOperandLiteral? literal)
    {
        Kind = kind;
        _text = text;
        Literal = literal;
    }

    public CpuOperandKind Kind { get; }

    /// <summary>The register, symbol, expression-text, or condition payload; null for literals.</summary>
    public string? Text => _text;

    public CpuOperandLiteral? Literal { get; }

    public bool IsValid =>
        Kind switch
        {
            CpuOperandKind.Register => !string.IsNullOrWhiteSpace(_text) && Literal is null,
            CpuOperandKind.Literal => Literal is not null && Literal.IsValid && _text is null,
            CpuOperandKind.Symbol => !string.IsNullOrWhiteSpace(_text) && Literal is null,
            CpuOperandKind.ExpressionText => !string.IsNullOrWhiteSpace(_text) && Literal is null,
            CpuOperandKind.Condition => !string.IsNullOrWhiteSpace(_text) && Literal is null,
            _ => false,
        };

    public static CpuOperand Register(string registerName)
    {
        ArgumentNullException.ThrowIfNull(registerName);
        return new CpuOperand(CpuOperandKind.Register, registerName, null);
    }

    public static CpuOperand LiteralOf(CpuOperandLiteral literal)
    {
        ArgumentNullException.ThrowIfNull(literal);
        return new CpuOperand(CpuOperandKind.Literal, null, literal);
    }

    public static CpuOperand Symbol(string symbolName)
    {
        ArgumentNullException.ThrowIfNull(symbolName);
        return new CpuOperand(CpuOperandKind.Symbol, symbolName, null);
    }

    public static CpuOperand Expression(string expressionText)
    {
        ArgumentNullException.ThrowIfNull(expressionText);
        return new CpuOperand(CpuOperandKind.ExpressionText, expressionText, null);
    }

    public static CpuOperand Condition(string conditionName)
    {
        ArgumentNullException.ThrowIfNull(conditionName);
        return new CpuOperand(CpuOperandKind.Condition, conditionName, null);
    }

    public bool Equals(CpuOperand? other)
    {
        if (other is null || Kind != other.Kind)
        {
            return false;
        }

        return string.Equals(_text, other._text, StringComparison.Ordinal)
            && (Literal is null ? other.Literal is null : Literal.Equals(other.Literal));
    }

    public override bool Equals(object? obj) => obj is CpuOperand other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, _text, Literal);

    public static bool operator ==(CpuOperand? left, CpuOperand? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(CpuOperand? left, CpuOperand? right) => !(left == right);
}
