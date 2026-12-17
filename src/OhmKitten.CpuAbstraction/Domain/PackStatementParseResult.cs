using OhmKitten.Common.Domain;

namespace OhmKitten.CpuAbstraction.Domain;

/// <summary>Outcome of parsing one statement against a pack: the instruction node plus diagnostics. A null node means the statement did not parse; diagnostics explain why.</summary>
public sealed class PackStatementParseResult
{
    private readonly CpuInstructionNode[] _nodes;
    private readonly Diagnostic[] _diagnostics;

    public PackStatementParseResult(CpuInstructionNode? node, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);

        Node = node;
        _nodes = node is null ? Array.Empty<CpuInstructionNode>() : new[] { node };
        _diagnostics = CopyOf(diagnostics);
    }

    private PackStatementParseResult(CpuInstructionNode[] nodes, Diagnostic[] diagnostics)
    {
        _nodes = nodes;
        Node = _nodes.Length > 0 ? _nodes[0] : null;
        _diagnostics = diagnostics;
    }

    public static PackStatementParseResult FromNodes(IReadOnlyList<CpuInstructionNode> nodes, IReadOnlyList<Diagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(diagnostics);
        return new PackStatementParseResult(CopyOf(nodes), CopyOf(diagnostics));
    }

    public CpuInstructionNode? Node { get; }

    public IReadOnlyList<CpuInstructionNode> Nodes => _nodes;

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public bool Success => Node is not null;

    private static T[] CopyOf<T>(IReadOnlyList<T> source)
    {
        var copy = new T[source.Count];
        for (var index = 0; index < source.Count; index++)
        {
            copy[index] = source[index];
        }

        return copy;
    }
}
