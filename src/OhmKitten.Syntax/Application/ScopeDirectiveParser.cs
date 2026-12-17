using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class ScopeDirectiveParser : IScopeDirectiveParser
{
    private const string SyntaxErrorCode = "OHM-SYN-001";
    private const string SyntaxErrorMessage = "Syntax error";

    public bool TryParse(
        StatementNode statement,
        string sourceName,
        int lineNumber,
        out ScopeDirectiveParseResult? result)
    {
        ArgumentNullException.ThrowIfNull(statement);

        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("A source name must not be empty.", nameof(sourceName));
        }

        if (lineNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lineNumber), "Source lines are one-based.");
        }

        result = null;

        var text = statement.Text;
        var headEnd = HeadTokenEnd(text);
        var head = text.Substring(0, headEnd);
        if (!ScopeDirectiveMnemonic.TryParseName(head, out var kind))
        {
            return false;
        }

        var regionStart = headEnd;
        while (regionStart < text.Length && ScopeDirectiveSyntax.IsTrivia(text[regionStart]))
        {
            regionStart++;
        }

        var names = new List<string>();
        var diagnostics = new List<Diagnostic>();
        if (regionStart < text.Length)
        {
            ReadNames(text, regionStart, statement.Column, sourceName, lineNumber, names, diagnostics);
        }

        result = ScopeDirectiveParseResult.FromNode(
            ScopeDirectiveNode.FromParts(kind, head, names),
            diagnostics);
        return true;
    }

    private static void ReadNames(
        string text,
        int regionStart,
        int statementColumn,
        string sourceName,
        int lineNumber,
        List<string> names,
        List<Diagnostic> diagnostics)
    {
        var itemStart = regionStart;
        var position = regionStart;
        while (position < text.Length)
        {
            if (text[position] == ScopeDirectiveSyntax.NameSeparator)
            {
                AddName(names, diagnostics, text, itemStart, position, position, statementColumn, sourceName, lineNumber);
                position++;
                itemStart = position;
                continue;
            }

            position++;
        }

        AddName(names, diagnostics, text, itemStart, position, position, statementColumn, sourceName, lineNumber);
    }

    private static void AddName(
        List<string> names,
        List<Diagnostic> diagnostics,
        string text,
        int start,
        int end,
        int separatorPosition,
        int statementColumn,
        string sourceName,
        int lineNumber)
    {
        var contentStart = start;
        while (contentStart < end && ScopeDirectiveSyntax.IsTrivia(text[contentStart]))
        {
            contentStart++;
        }

        var contentEnd = end;
        while (contentEnd > contentStart && ScopeDirectiveSyntax.IsTrivia(text[contentEnd - 1]))
        {
            contentEnd--;
        }

        if (contentEnd == contentStart)
        {
            diagnostics.Add(new Diagnostic(
                Code(SyntaxErrorCode),
                new SourceLocation(sourceName, lineNumber, statementColumn + separatorPosition),
                string.Concat(
                    SyntaxErrorMessage,
                    ": an empty name item declares nothing.")));
            return;
        }

        names.Add(text.Substring(contentStart, contentEnd - contentStart));
    }

    private static int HeadTokenEnd(string text)
    {
        var position = 0;
        while (position < text.Length && !ScopeDirectiveSyntax.IsTrivia(text[position]))
        {
            position++;
        }

        return position;
    }

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException($"The diagnostic code '{value}' is malformed.");
        }

        return code;
    }
}
