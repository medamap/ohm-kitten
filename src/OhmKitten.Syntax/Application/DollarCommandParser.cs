using OhmKitten.Common.Domain;
using OhmKitten.Syntax.Domain;

namespace OhmKitten.Syntax.Application;

internal sealed class DollarCommandParser : IDollarCommandParser
{
    public bool TryParse(
        StatementNode statement,
        string sourceName,
        int lineNumber,
        out DollarCommandParseResult? result)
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
        if (!DollarCommandMnemonic.TryParseHead(head, out var kind))
        {
            return false;
        }

        var regionStart = headEnd;
        while (regionStart < text.Length && IsTrivia(text[regionStart]))
        {
            regionStart++;
        }

        var regionEnd = text.Length;
        while (regionEnd > regionStart && IsTrivia(text[regionEnd - 1]))
        {
            regionEnd--;
        }

        result = DollarCommandParseResult.FromNode(
            DollarCommandNode.FromParts(kind, head, text.Substring(regionStart, regionEnd - regionStart)),
            Array.Empty<Diagnostic>());
        return true;
    }

    private static int HeadTokenEnd(string text)
    {
        var position = 0;
        while (position < text.Length && !IsTrivia(text[position]))
        {
            position++;
        }

        return position;
    }

    private static bool IsTrivia(char value) => value == ' ' || value == '\t' || value == '\r' || value == '\n';
}
