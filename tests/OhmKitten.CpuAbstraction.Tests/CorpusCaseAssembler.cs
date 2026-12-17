using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Common.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>The stage-1 wired harness: one statement through the pack-driven parser, the fixture resolver, and the pack encoder, under Strict options. Anything needing Session resolution (symbols, expressions, anything but registers/literals/conditions) fails loudly so the case can move to recorded/.</summary>
internal sealed class CorpusCaseAssembler : ICaseAssembler
{
    private readonly ResolvedCpuPack _pack;
    private readonly IPackStatementParser _parser;
    private readonly IPackEncoder _encoder;

    internal CorpusCaseAssembler(ResolvedCpuPack pack, IPackStatementParser parser, IPackEncoder encoder)
    {
        _pack = pack;
        _parser = parser;
        _encoder = encoder;
    }

    internal static CorpusCaseAssembler Wired() =>
        new(Z80NativeFixtures.Z80NativePack(), Z80SyntaxFixtures.Parser(), PackFixtures.Encoder());

    public CaseAssemblyResult AssembleCase(string sourceFragment)
    {
        var parsed = _parser.ParseStatement(sourceFragment, _pack, CpuAssemblyState.Empty, Z80SyntaxFixtures.Strict);
        if (!parsed.Success || parsed.Node is null)
        {
            return new CaseAssemblyResult(Array.Empty<byte>(), CodesOf(parsed.Diagnostics));
        }

        GuardResolvable(sourceFragment, parsed.Node);
        var resolved = Z80NativeFixtures.Resolve(parsed.Node);
        var encoded = _encoder.Encode(parsed.Node, resolved, _pack, CpuAssemblyState.Empty);
        return new CaseAssemblyResult(encoded.Bytes, CodesOf(encoded.Diagnostics));
    }

    private static void GuardResolvable(string sourceFragment, CpuInstructionNode node)
    {
        for (var index = 0; index < node.Operands.Count; index++)
        {
            var kind = node.Operands[index].Kind;
            if (kind != CpuOperandKind.Register && kind != CpuOperandKind.Literal && kind != CpuOperandKind.Condition)
            {
                throw new InvalidOperationException(string.Concat(
                    "The corpus harness resolves registers, literals, and conditions only (",
                    kind.ToString(),
                    " in '",
                    sourceFragment,
                    "'); the case belongs in recorded/."));
            }
        }
    }

    private static string[] CodesOf(IReadOnlyList<Diagnostic> diagnostics)
    {
        var codes = new string[diagnostics.Count];
        for (var index = 0; index < diagnostics.Count; index++)
        {
            codes[index] = diagnostics[index].Code.Value;
        }

        return codes;
    }
}
