using System.Text;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Parses one .case file (corpus README). Strict and fail-closed: unknown, duplicated, or missing headers, out-of-vocabulary suites/classes, malformed bytes or codes, and empty evidence/provenance/source all throw <see cref="CorpusFormatException"/> naming the file and line. Written without regex or culture-sensitive operations so the future C++ port can mirror it.</summary>
internal static class CorpusCaseReader
{
    internal static readonly string[] Suites =
    {
        "historical-compat",
        "architectural-conformance",
        "strict-diagnostics",
        "relaxation",
        "reproducibility",
    };

    internal static readonly string[] Classes =
    {
        "pseudo",
        "ld8",
        "ld16-arith",
        "notation-quirks",
        "structured",
        "macro",
        "conditional",
        "module",
        "expression",
        "diagnostic",
    };

    internal static CorpusCase ReadFile(string corpusRoot, string relativePath)
    {
        var fullPath = Path.Combine(corpusRoot, relativePath);
        var bytes = File.ReadAllBytes(fullPath);
        string text;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException ex)
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": not valid UTF-8 (", ex.Message, ")."));
        }

        return Parse(relativePath, text);
    }

    internal static CorpusCase Parse(string relativePath, string text)
    {
        var lines = SplitLines(text);
        var sourceAt = FindSourceMarker(relativePath, lines);

        var headers = ParseHeaders(relativePath, lines, sourceAt);
        var id = Required(headers, relativePath, "id", sourceAt);
        var suite = Required(headers, relativePath, "suite", sourceAt);
        var @class = Required(headers, relativePath, "class", sourceAt);
        var bytesText = Required(headers, relativePath, "bytes", sourceAt);
        var diagnosticsText = Required(headers, relativePath, "diagnostics", sourceAt);
        var evidence = Required(headers, relativePath, "evidence", sourceAt);
        var provenance = Required(headers, relativePath, "provenance", sourceAt);

        ValidateId(relativePath, id);
        ValidateVocabulary(relativePath, "suite", suite, Suites);
        ValidateVocabulary(relativePath, "class", @class, Classes);
        var bytes = ParseBytes(relativePath, bytesText);
        var diagnostics = ParseDiagnostics(relativePath, diagnosticsText);
        if (evidence.Length == 0)
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": evidence must not be empty."));
        }

        if (provenance.Length == 0)
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": provenance must not be empty."));
        }

        var sourceLines = new List<string>();
        for (var index = sourceAt + 1; index < lines.Count; index++)
        {
            sourceLines.Add(lines[index]);
        }

        if (sourceLines.Count == 0)
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": source needs at least one line."));
        }

        var source = string.Join("\n", sourceLines);
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": source must not be blank."));
        }

        return new CorpusCase(
            relativePath,
            id,
            suite,
            @class,
            bytes,
            diagnostics,
            evidence,
            provenance,
            source);
    }

    private static List<string> SplitLines(string text)
    {
        var raw = text.Split('\n');
        var lines = new List<string>(raw.Length);
        for (var index = 0; index < raw.Length; index++)
        {
            var line = raw[index];
            if (line.Length > 0 && line[line.Length - 1] == '\r')
            {
                line = line.Substring(0, line.Length - 1);
            }

            lines.Add(line);
        }

        if (lines.Count > 0 && lines[lines.Count - 1].Length == 0 && text.EndsWith("\n", StringComparison.Ordinal))
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    private static int FindSourceMarker(string relativePath, List<string> lines)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            if (string.Equals(lines[index], "source:", StringComparison.Ordinal))
            {
                return index;
            }
        }

        throw new CorpusFormatException(string.Concat(relativePath, ": missing source: marker."));
    }

    private static Dictionary<string, string> ParseHeaders(string relativePath, List<string> lines, int sourceAt)
    {
        var headers = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < sourceAt; index++)
        {
            var line = lines[index];
            if (line.Length == 0 || IsBlank(line) || line[0] == '#')
            {
                continue;
            }

            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                throw new CorpusFormatException(string.Concat(
                    relativePath, ":", (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ": header lines need key: value."));
            }

            var key = line.Substring(0, colon).Trim();
            var value = line.Substring(colon + 1).Trim();
            if (key.Length == 0 || !IsKnownKey(key))
            {
                throw new CorpusFormatException(string.Concat(
                    relativePath, ":", (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ": unknown header '", key, "'."));
            }

            if (headers.ContainsKey(key))
            {
                throw new CorpusFormatException(string.Concat(
                    relativePath, ":", (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ": duplicated header '", key, "'."));
            }

            headers[key] = value;
        }

        return headers;
    }

    private static bool IsBlank(string line)
    {
        for (var index = 0; index < line.Length; index++)
        {
            if (!char.IsWhiteSpace(line[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsKnownKey(string key) =>
        string.Equals(key, "id", StringComparison.Ordinal)
        || string.Equals(key, "suite", StringComparison.Ordinal)
        || string.Equals(key, "class", StringComparison.Ordinal)
        || string.Equals(key, "bytes", StringComparison.Ordinal)
        || string.Equals(key, "diagnostics", StringComparison.Ordinal)
        || string.Equals(key, "evidence", StringComparison.Ordinal)
        || string.Equals(key, "provenance", StringComparison.Ordinal);

    private static string Required(Dictionary<string, string> headers, string relativePath, string key, int sourceAt)
    {
        if (headers.TryGetValue(key, out var value))
        {
            return value;
        }

        throw new CorpusFormatException(string.Concat(
            relativePath, ": missing header '", key, "' before line ",
            (sourceAt + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "."));
    }

    private static void ValidateId(string relativePath, string id)
    {
        if (id.Length == 0)
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": id must not be empty."));
        }

        for (var index = 0; index < id.Length; index++)
        {
            if (char.IsWhiteSpace(id[index]))
            {
                throw new CorpusFormatException(string.Concat(relativePath, ": id must not contain whitespace."));
            }
        }
    }

    private static void ValidateVocabulary(string relativePath, string key, string value, string[] vocabulary)
    {
        for (var index = 0; index < vocabulary.Length; index++)
        {
            if (string.Equals(value, vocabulary[index], StringComparison.Ordinal))
            {
                return;
            }
        }

        throw new CorpusFormatException(string.Concat(relativePath, ": unknown ", key, " '", value, "'."));
    }

    private static PackBytesExpectation ParseBytes(string relativePath, string text)
    {
        if (string.Equals(text, "undetermined", StringComparison.Ordinal))
        {
            return PackBytesExpectation.Undetermined();
        }

        if (string.Equals(text, "empty", StringComparison.Ordinal))
        {
            return PackBytesExpectation.Exact(Array.Empty<byte>());
        }

        if (text.Length == 0)
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": bytes needs undetermined, empty, or hex pairs."));
        }

        var tokens = text.Split(' ');
        var bytes = new byte[tokens.Length];
        for (var index = 0; index < tokens.Length; index++)
        {
            bytes[index] = ParseHexByte(relativePath, tokens[index]);
        }

        return PackBytesExpectation.Exact(bytes);
    }

    private static byte ParseHexByte(string relativePath, string token)
    {
        if (token.Length != 2 || !IsUpperHex(token[0]) || !IsUpperHex(token[1]))
        {
            throw new CorpusFormatException(string.Concat(relativePath, ": bytes needs uppercase hex pairs, found '", token, "'."));
        }

        return (byte)((Nibble(token[0]) << 4) | Nibble(token[1]));
    }

    private static bool IsUpperHex(char c) =>
        (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');

    private static int Nibble(char c) => c <= '9' ? c - '0' : c - 'A' + 10;

    private static string[] ParseDiagnostics(string relativePath, string text)
    {
        if (text.Length == 0)
        {
            return Array.Empty<string>();
        }

        var parts = text.Split(',');
        var codes = new string[parts.Length];
        for (var index = 0; index < parts.Length; index++)
        {
            var code = parts[index].Trim();
            if (!IsCodeShape(code))
            {
                throw new CorpusFormatException(string.Concat(relativePath, ": diagnostics needs OHM-XXX-nnn codes, found '", code, "'."));
            }

            codes[index] = code;
        }

        return codes;
    }

    private static bool IsCodeShape(string code)
    {
        if (code.Length != 11
            || code[0] != 'O' || code[1] != 'H' || code[2] != 'M' || code[3] != '-'
            || code[7] != '-')
        {
            return false;
        }

        for (var index = 4; index <= 6; index++)
        {
            if (code[index] < 'A' || code[index] > 'Z')
            {
                return false;
            }
        }

        for (var index = 8; index <= 10; index++)
        {
            if (code[index] < '0' || code[index] > '9')
            {
                return false;
            }
        }

        return true;
    }
}
