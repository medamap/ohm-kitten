using System.Text;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Parses the corpus manifests (corpus/manifest.tsv and corpus/survey/manifest.tsv). The manifests are generated records; the tests re-derive their contents from the real files.</summary>
internal static class CorpusManifest
{
    internal sealed class Entry
    {
        internal Entry(string path, string sha256, string suite, string @class, string bytes)
        {
            Path = path;
            Sha256 = sha256;
            Suite = suite;
            Class = @class;
            Bytes = bytes;
        }

        internal string Path { get; }

        internal string Sha256 { get; }

        internal string Suite { get; }

        internal string Class { get; }

        internal string Bytes { get; }
    }

    internal sealed class SurveyEntry
    {
        internal SurveyEntry(string disk, string file, string bytes, string sha12, string verdict, string usedBy)
        {
            Disk = disk;
            File = file;
            Bytes = bytes;
            Sha12 = sha12;
            Verdict = verdict;
            UsedBy = usedBy;
        }

        internal string Disk { get; }

        internal string File { get; }

        internal string Bytes { get; }

        internal string Sha12 { get; }

        internal string Verdict { get; }

        internal string UsedBy { get; }
    }

    internal static IReadOnlyList<Entry> LoadEntries(string corpusRoot)
    {
        var lines = ReadLines(Path.Combine(corpusRoot, "manifest.tsv"));
        if (lines.Count == 0 || !string.Equals(lines[0], "path\tsha256\tsuite\tclass\tbytes", StringComparison.Ordinal))
        {
            throw new CorpusFormatException("manifest.tsv: missing header path/sha256/suite/class/bytes.");
        }

        var entries = new List<Entry>(lines.Count - 1);
        for (var index = 1; index < lines.Count; index++)
        {
            var cells = lines[index].Split('\t');
            if (cells.Length != 5)
            {
                throw new CorpusFormatException(string.Concat("manifest.tsv:", (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), ": needs 5 tab cells."));
            }

            entries.Add(new Entry(cells[0], cells[1], cells[2], cells[3], cells[4]));
        }

        return entries;
    }

    internal static IReadOnlyList<SurveyEntry> LoadSurveyEntries(string corpusRoot)
    {
        var lines = ReadLines(Path.Combine(corpusRoot, "survey", "manifest.tsv"));
        if (lines.Count == 0 || !string.Equals(lines[0], "disk\tfile\tbytes\tsha12\tverdict\tused_by", StringComparison.Ordinal))
        {
            throw new CorpusFormatException("survey/manifest.tsv: missing header disk/file/bytes/sha12/verdict/used_by.");
        }

        var entries = new List<SurveyEntry>(lines.Count - 1);
        for (var index = 1; index < lines.Count; index++)
        {
            var cells = lines[index].Split('\t');
            if (cells.Length != 6)
            {
                throw new CorpusFormatException(string.Concat("survey/manifest.tsv:", (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), ": needs 6 tab cells."));
            }

            entries.Add(new SurveyEntry(cells[0], cells[1], cells[2], cells[3], cells[4], cells[5]));
        }

        return entries;
    }

    private static List<string> ReadLines(string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8);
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
}
