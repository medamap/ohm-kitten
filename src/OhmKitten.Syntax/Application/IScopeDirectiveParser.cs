using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>Classifies one statement as a PUBLIC/EXTRN scope directive.</summary>
public interface IScopeDirectiveParser
{
    /// <summary>
    /// Frames one statement as a scope-directive node when its head token is
    /// PUBLIC or EXTRN. Other statements return false for later stages.
    /// </summary>
    /// <param name="statement">The statement to frame; never null.</param>
    /// <param name="sourceName">The containing source name; never blank.</param>
    /// <param name="lineNumber">The one-based line number.</param>
    /// <param name="result">The parse result when the head matches; otherwise null.</param>
    /// <returns>True when the statement head is PUBLIC or EXTRN.</returns>
    bool TryParse(
        StatementNode statement,
        string sourceName,
        int lineNumber,
        out ScopeDirectiveParseResult? result);
}
