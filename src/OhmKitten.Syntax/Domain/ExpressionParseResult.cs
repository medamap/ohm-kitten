using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

/// <summary>Outcome of parsing one expression string into an <see cref="ExpressionNode"/>.</summary>
public sealed class ExpressionParseResult
{
    private readonly Diagnostic[] _diagnostics;

    private ExpressionParseResult(ExpressionNode? node, Diagnostic[] diagnostics)
    {
        Node = node;
        _diagnostics = diagnostics;
    }

    public ExpressionNode? Node { get; }

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public bool Success => Node is not null && _diagnostics.Length == 0;

    public static ExpressionParseResult Succeeded(ExpressionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new ExpressionParseResult(node, Array.Empty<Diagnostic>());
    }

    public static ExpressionParseResult Failed(IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (diagnostics.Count == 0)
        {
            throw new ArgumentException("A failed expression parse requires at least one diagnostic.", nameof(diagnostics));
        }

        return new ExpressionParseResult(null, diagnostics.ToArray());
    }
}
