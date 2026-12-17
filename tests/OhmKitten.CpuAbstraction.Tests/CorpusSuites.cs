using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Tests;

/// <summary>Loads corpus suites from the test output directory (the test project copies corpus/ there). Suites sort by case id so runs are deterministic.</summary>
internal static class CorpusSuites
{
    internal static string Root => Path.Combine(AppContext.BaseDirectory, "corpus");

    internal static IReadOnlyList<CorpusCase> LoadSuite(string suiteDirectory)
    {
        var directory = Path.Combine(Root, suiteDirectory);
        var files = Directory.GetFiles(directory, "*.case", SearchOption.TopDirectoryOnly);
        Array.Sort(files, StringComparer.Ordinal);

        var cases = new List<CorpusCase>(files.Length);
        for (var index = 0; index < files.Length; index++)
        {
            var relative = Path.Combine(suiteDirectory, Path.GetFileName(files[index]));
            cases.Add(CorpusCaseReader.ReadFile(Root, relative));
        }

        cases.Sort(static (left, right) => string.Compare(left.Id, right.Id, StringComparison.Ordinal));
        return cases;
    }

    internal static IReadOnlyList<CorpusCase> LoadAll() =>
        LoadSuite("valid")
            .Concat(LoadSuite("invalid"))
            .Concat(LoadSuite("boundary"))
            .Concat(LoadSuite("recorded"))
            .Concat(LoadSuite("survey"))
            .ToArray();

    internal static PackVerificationKit ToKit(IReadOnlyList<CorpusCase> cases)
    {
        var kitCases = new PackConformanceCase[cases.Count];
        for (var index = 0; index < cases.Count; index++)
        {
            kitCases[index] = new PackConformanceCase(
                cases[index].Id,
                cases[index].Source,
                cases[index].Bytes,
                cases[index].DiagnosticCodes);
        }

        return new PackVerificationKit(kitCases);
    }

    internal static ResolvedCpuPack ResolveWithKit(string packId, PackVerificationKit kit)
    {
        var root = PackFixtures.RootPack(packId, "corpus", kit: kit);
        var result = PackFixtures.Loader().Resolve(root, Array.Empty<CpuPack>());
        if (!result.Success || result.Resolved is null)
        {
            throw new InvalidOperationException(string.Concat("The corpus kit pack must resolve: ", packId, "."));
        }

        return result.Resolved;
    }
}
