using System.Globalization;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.AssemblerCore.Application;
using OhmKitten.Common.Domain;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using OhmKitten.Options.Domain;

namespace OhmKitten.Pure.Cli;

/// <summary>
/// Thin presentation host for the pure standard Z80 command-line assembler.
/// Delegates all assembly work to <see cref="OhmAssembler"/> using the
/// <see cref="SessionOptionsMapper.PureZ80DialectId"/> dialect and the shipped
/// Z80 CPU pack, rejecting OHM-specific syntax extensions via diagnostics.
/// </summary>
public static class PureZ80CliApp
{
    public const string ProductName = "ohm-kitten-pure";
    public const string Version = "V20261218A";

    public const int ExitSuccess = 0;
    public const int ExitAssemblyError = 1;
    public const int ExitUsageOrIoError = 2;

    static PureZ80CliApp()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Runs the pure Z80 CLI with explicit output/error writers for testability.</summary>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        if (!TryParseArguments(args, out var parsed, out var parseError))
        {
            stderr.WriteLine($"{ProductName}: {parseError}");
            stderr.WriteLine($"Try '{ProductName} --help' for usage.");
            return ExitUsageOrIoError;
        }

        if (parsed.ShowHelp)
        {
            WriteHelp(stdout);
            return ExitSuccess;
        }

        if (parsed.ShowVersion)
        {
            stdout.WriteLine($"{ProductName} {Version}");
            stdout.WriteLine(AssemblySessionConfiguration.DefaultCredits);
            return ExitSuccess;
        }

        string inputPath = parsed.InputPath!;
        if (!File.Exists(inputPath))
        {
            stderr.WriteLine($"{ProductName}: input file not found: '{inputPath}'");
            return ExitUsageOrIoError;
        }

        string outputPath = parsed.OutputPath ?? Path.ChangeExtension(inputPath, ".bin");

        string? packPath = ResolvePackPath(parsed.PackPath);
        if (packPath is null || !File.Exists(packPath))
        {
            stderr.WriteLine(parsed.PackPath is not null
                ? $"{ProductName}: CPU pack file not found: '{parsed.PackPath}'"
                : $"{ProductName}: could not locate bundled 'packs/z80/z80.pack.json'. Specify --pack <file>.");
            return ExitUsageOrIoError;
        }

        string sourceText;
        try
        {
            var encoding = Encoding.GetEncoding(parsed.SourceEncoding.CodePage);
            sourceText = File.ReadAllText(inputPath, encoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            stderr.WriteLine($"{ProductName}: failed to read '{inputPath}': {ex.Message}");
            return ExitUsageOrIoError;
        }

        ResolvedCpuPack pack;
        try
        {
            if (!TryLoadPack(packPath, out pack!, out var packError))
            {
                stderr.WriteLine($"{ProductName}: failed to load CPU pack '{packPath}': {packError}");
                return ExitUsageOrIoError;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
        {
            stderr.WriteLine($"{ProductName}: failed to load CPU pack '{packPath}': {ex.Message}");
            return ExitUsageOrIoError;
        }

        var options = new AssembleOptions
        {
            Cpu = CpuId.Z80,
            SourceTextEncoding = parsed.SourceEncoding,
            AllowLowerCaseMnemonics = parsed.AllowLowerCaseMnemonics,
            AllowMultiStatement = false,
            Mode = parsed.Mode,
            StrictNamespaces = parsed.StrictNamespaces,
        };

        var sessionConfig = SessionOptionsMapper.ToSessionConfiguration(
            options,
            dialectId: SessionOptionsMapper.PureZ80DialectId);

        var linkOptions = new LinkOptions(LinkMode.RespectAllOrg)
        {
            ForceTraditional = parsed.ForceTraditional,
            NamespacePlacements = parsed.Placements
        };
        using var assembler = OhmAssembler.Create(b => b.AddCpuPack(pack)
            .ConfigureServices(services => services.AddSingleton(SessionOptionsMapper.ToLinkRequest(linkOptions))));
        var entryName = Path.GetFileName(inputPath);
        var result = assembler.Facade.Assemble(sourceText, entryName, sessionConfig);

        if (!result.Success)
        {
            WriteDiagnostics(stderr, result.Diagnostics.Where(d => !d.IsWarning).ToArray());
            return ExitAssemblyError;
        }

        try
        {
            foreach (var warning in result.Diagnostics.Where(d => d.IsWarning))
                stderr.WriteLine($"warning {warning.Code}: {warning.Message}");
            var bytes = result.Image.ToArray();
            if (parsed.Placements.Count > 0 && result.PlacedImages.Count > 1)
            {
                // A raw file has no address records. Preserve gaps between placed groups.
                var start = result.PlacedImages[0].StartAddress.Value;
                var last = result.PlacedImages[^1];
                bytes = new byte[last.StartAddress.Value + last.Length - start];
                foreach (var image in result.PlacedImages)
                {
                    image.Bytes.Span.CopyTo(bytes.AsSpan(image.StartAddress.Value - start));
                }
            }

            WriteBytesWithParentDirectory(outputPath, bytes);

            if (parsed.ListPath is not null && result.Listing is not null)
            {
                WriteTextWithParentDirectory(parsed.ListPath, result.Listing);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            stderr.WriteLine($"{ProductName}: failed to write output: {ex.Message}");
            return ExitUsageOrIoError;
        }

        return ExitSuccess;
    }

    internal static void WriteDiagnostics(TextWriter writer, IReadOnlyList<Diagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Location is { } loc)
            {
                writer.WriteLine($"{loc.SourceName}:{loc.Line}:{loc.Column}: [{diagnostic.Code}] {diagnostic.Message}");
            }
            else
            {
                writer.WriteLine($"[{diagnostic.Code}] {diagnostic.Message}");
            }
        }
    }

    private static bool TryLoadPack(string packPath, out ResolvedCpuPack? resolvedPack, out string? error)
    {
        resolvedPack = null;
        error = null;

        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        using var provider = services.BuildServiceProvider();

        var reader = provider.GetRequiredService<ICpuPackJsonReader>();
        var loader = provider.GetRequiredService<ICpuPackLoader>();

        var packJson = File.ReadAllText(packPath, Encoding.UTF8);
        var pack = reader.Read(packJson);
        var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());
        if (!resolved.Success || resolved.Resolved is null)
        {
            error = string.Join("; ", resolved.Diagnostics.Select(d => $"{d.Code}: {d.Message}"));
            return false;
        }

        resolvedPack = resolved.Resolved;
        return true;
    }

    private static string? ResolvePackPath(string? explicitPackPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPackPath))
        {
            return explicitPackPath;
        }

        var bundled = Path.Combine(AppContext.BaseDirectory, "packs", "z80", "z80.pack.json");
        if (File.Exists(bundled))
        {
            return bundled;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.pack.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private static void WriteBytesWithParentDirectory(string path, byte[] bytes)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllBytes(path, bytes);
    }

    private static void WriteTextWithParentDirectory(string path, string text)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void WriteHelp(TextWriter writer)
    {
        writer.WriteLine($"{ProductName} {Version} — Pure standard Z80 assembler");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine($"  {ProductName} <input.asm> [-o <output.bin>] [options]");
        writer.WriteLine($"  {ProductName} <input.asm> <output.bin> [options]");
        writer.WriteLine();
        writer.WriteLine("Options:");
        writer.WriteLine("  --traditional | --modern    Select segment checks (default Traditional)");
        writer.WriteLine("  --force-traditional         Ignore Modern stamps for this link");
        writer.WriteLine("  --strict-namespaces         Require qualified symbol references");
        writer.WriteLine("  --org GROUP=ADDRESS         Set namespace origin (decimal or 0x hex)");
        writer.WriteLine("  --alignment GROUP=N         Align namespace start upwards to N bytes");
        writer.WriteLine("  -o, --output <file>         Output binary file path (default: <input>.bin)");
        writer.WriteLine("  -l, --list <file>           Write assembly listing to <file>");
        writer.WriteLine("  -k, --lowercase             Allow lowercase mnemonics and register names");
        writer.WriteLine("  --encoding <utf-8|shift_jis> Source text encoding (default: utf-8)");
        writer.WriteLine("  --pack <file>               Override Z80 CPU pack JSON path");
        writer.WriteLine("  -h, --help                  Show this help and exit");
        writer.WriteLine("  -v, --version               Show version and credits and exit");
        writer.WriteLine();
        writer.WriteLine("Language scope:");
        writer.WriteLine("  Accepts standard Zilog Z80 mnemonics and common pseudo-instructions");
        writer.WriteLine("  (ORG, OFFSET, DB, DM, DW, DS, EQU, ASET, END).");
        writer.WriteLine("  Rejects OHM-specific syntax extensions (assignment form A=B, structured");
        writer.WriteLine("  control flow IF/WHILE/UNTIL/DO/{}/[], $-commands, headless CALL,");
        writer.WriteLine("  CALL+RET collapse, multi-operand shorthand, chained 3-op LD) with diagnostics.");
        writer.WriteLine();
        writer.WriteLine("Exit codes:");
        writer.WriteLine("  0  Assembly succeeded and output binary was written");
        writer.WriteLine("  1  Assembly failed with diagnostics (no output binary written)");
        writer.WriteLine("  2  CLI argument error or file I/O error");
    }

    private static bool TryParseArguments(string[] args, out ParsedArgs result, out string? error)
    {
        result = default;
        error = null;

        if (args.Length == 0)
        {
            error = "an input source file is required.";
            return false;
        }

        string? inputPath = null;
        string? outputPath = null;
        string? listPath = null;
        string? packPath = null;
        bool allowLower = false;
        AssemblyMode? mode = null;
        bool forceTraditional = false;
        bool strict = false;
        var placements = new Dictionary<string, NamespacePlacement>(StringComparer.Ordinal);
        TextEncoding encoding = TextEncoding.Utf8;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--traditional":
                case "--modern":
                    var selected = arg == "--modern" ? AssemblyMode.Modern : AssemblyMode.Traditional;
                    if (mode.HasValue && mode != selected)
                    {
                        error = "--traditional and --modern cannot be combined.";
                        return false;
                    }
                    mode = selected;
                    break;
                case "--force-traditional":
                    forceTraditional = true;
                    break;
                case "--strict-namespaces":
                    strict = true;
                    break;

                case "--org":
                case "--alignment":
                    if (++i >= args.Length || !TrySetPlacement(arg, args[i], placements))
                    {
                        error = $"option '{arg}' requires GROUP=VALUE.";
                        return false;
                    }

                    break;

                case "-h":
                case "--help":
                    result = new ParsedArgs { ShowHelp = true };
                    return true;

                case "-v":
                case "--version":
                    result = new ParsedArgs { ShowVersion = true };
                    return true;

                case "-k":
                case "--lowercase":
                    allowLower = true;
                    break;

                case "-o":
                case "--output":
                    if (i + 1 >= args.Length)
                    {
                        error = $"option '{arg}' requires a file path.";
                        return false;
                    }

                    outputPath = args[++i];
                    break;

                case "-l":
                case "--list":
                    if (i + 1 >= args.Length)
                    {
                        error = $"option '{arg}' requires a file path.";
                        return false;
                    }

                    listPath = args[++i];
                    break;

                case "--pack":
                    if (i + 1 >= args.Length)
                    {
                        error = $"option '{arg}' requires a file path.";
                        return false;
                    }

                    packPath = args[++i];
                    break;

                case "--encoding":
                    if (i + 1 >= args.Length)
                    {
                        error = "option '--encoding' requires 'utf-8' or 'shift_jis'.";
                        return false;
                    }

                    var encValue = args[++i];
                    if (string.Equals(encValue, "utf-8", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(encValue, "utf8", StringComparison.OrdinalIgnoreCase))
                    {
                        encoding = TextEncoding.Utf8;
                    }
                    else if (string.Equals(encValue, "shift_jis", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(encValue, "shift-jis", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(encValue, "sjis", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(encValue, "cp932", StringComparison.OrdinalIgnoreCase))
                    {
                        encoding = TextEncoding.ShiftJis;
                    }
                    else
                    {
                        error = $"unsupported encoding '{encValue}'. Expected 'utf-8' or 'shift_jis'.";
                        return false;
                    }

                    break;

                default:
                    if (arg.StartsWith("-", StringComparison.Ordinal))
                    {
                        error = $"unknown option '{arg}'.";
                        return false;
                    }

                    if (inputPath is null)
                    {
                        inputPath = arg;
                    }
                    else if (outputPath is null)
                    {
                        outputPath = arg;
                    }
                    else
                    {
                        error = $"unexpected extra argument '{arg}'.";
                        return false;
                    }

                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath))
        {
            error = "an input source file is required.";
            return false;
        }

        result = new ParsedArgs
        {
            InputPath = inputPath,
            Mode = mode ?? AssemblyMode.Traditional,
            ForceTraditional = forceTraditional,
            StrictNamespaces = strict,
            Placements = placements.Values.ToArray(),
            OutputPath = outputPath,
            ListPath = listPath,
            PackPath = packPath,
            AllowLowerCaseMnemonics = allowLower,
            SourceEncoding = encoding,
        };
        return true;
    }

    private static bool TrySetPlacement(string option, string assignment,
        Dictionary<string, NamespacePlacement> placements)
    {
        var parts = assignment.Split('=', 2);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0])) return false;

        var hex = parts[1].StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        if (!int.TryParse(hex ? parts[1][2..] : parts[1], hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None,
            CultureInfo.InvariantCulture, out var value) || value < 0)
        {
            return false;
        }

        var name = parts[0];
        placements.TryGetValue(name, out var previous);
        if (option == "--org")
        {
            if (!Address.TryCreate(value, out var origin)) return false;
            placements[name] = new NamespacePlacement(name, origin, previous?.Alignment ?? 1);
        }
        else
        {
            if (value == 0) return false;
            placements[name] = new NamespacePlacement(name, previous?.Origin, value);
        }

        return true;
    }

    private readonly struct ParsedArgs
    {
        public AssemblyMode Mode { get; init; }
        public bool ForceTraditional { get; init; }
        public bool StrictNamespaces { get; init; }
        public IReadOnlyList<NamespacePlacement> Placements { get; init; }
        public bool ShowHelp { get; init; }
        public bool ShowVersion { get; init; }
        public string? InputPath { get; init; }
        public string? OutputPath { get; init; }
        public string? ListPath { get; init; }
        public string? PackPath { get; init; }
        public bool AllowLowerCaseMnemonics { get; init; }
        public TextEncoding SourceEncoding { get; init; }
    }
}
