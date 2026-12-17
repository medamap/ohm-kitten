namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>A malformed corpus file. The message always names the file and the offending line so case-authoring mistakes surface loudly.</summary>
internal sealed class CorpusFormatException : Exception
{
    internal CorpusFormatException(string message)
        : base(message)
    {
    }
}
