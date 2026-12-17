using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

/// <summary>Classifies one line-aware statement as a structured statement.</summary>
public interface IStructuredStatementParser
{
    /// <summary>
    /// Frames one statement as a structured-statement node when its head token
    /// is a structured head. The containing line is required because the IF
    /// and EF line forms depend on whether statements follow on the same
    /// line. Other statements return false for later stages.
    /// </summary>
    /// <param name="line">The containing line node; never null.</param>
    /// <param name="statementIndex">The zero-based statement index within the line.</param>
    /// <param name="result">The parse result when the head matches; otherwise null.</param>
    /// <returns>True when the statement head is a structured head.</returns>
    bool TryParse(
        LineNode line,
        int statementIndex,
        out StructuredStatementParseResult? result);

    /// <summary>
    /// Frames one statement as a structured-statement node using the supplied
    /// expression options (Y and % switches) when parsing condition and DO
    /// initial-value expressions.
    /// </summary>
    bool TryParse(
        LineNode line,
        int statementIndex,
        ExpressionParserOptions expressionOptions,
        out StructuredStatementParseResult? result);
}
