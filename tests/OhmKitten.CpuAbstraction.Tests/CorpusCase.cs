using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>One parsed conformance case (corpus README): an identifier, a logical suite, a §D.1 class, a byte expectation, expected diagnostic codes, evidence, provenance, and a verbatim source fragment.</summary>
internal sealed class CorpusCase
{
    internal CorpusCase(
        string relativePath,
        string id,
        string suite,
        string @class,
        PackBytesExpectation bytes,
        IReadOnlyList<string> diagnosticCodes,
        string evidence,
        string provenance,
        string source)
    {
        RelativePath = relativePath;
        Id = id;
        Suite = suite;
        Class = @class;
        Bytes = bytes;
        DiagnosticCodes = diagnosticCodes;
        Evidence = evidence;
        Provenance = provenance;
        Source = source;
    }

    internal string RelativePath { get; }

    internal string Id { get; }

    internal string Suite { get; }

    internal string Class { get; }

    internal PackBytesExpectation Bytes { get; }

    internal IReadOnlyList<string> DiagnosticCodes { get; }

    internal string Evidence { get; }

    internal string Provenance { get; }

    internal string Source { get; }

    internal int SourceLineCount
    {
        get
        {
            var count = 1;
            for (var index = 0; index < Source.Length; index++)
            {
                if (Source[index] == '\n')
                {
                    count++;
                }
            }

            return count;
        }
    }
}
