# OHM-Kitten

A cross-assembler that reimplements the Z80 assembler "OHM-Z80" on a modern foundation.

OHM-Z80 was developed by Nobuaki Onuki and published in the March 1990 issue of Oh!X magazine; it is an assembler that runs on S-OS. With expression evaluation, structured control flow, macros, and module splitting with linking, it was an exceptionally capable assembler for its time. OHM-Kitten is a from-scratch reimplementation of it as a .NET library (DLLs), aiming for grammar compatibility. It is an independent project created for compatibility purposes and is not affiliated with the original author or the publisher.

About the name: an abandoned newborn kitten was taken in and raised by a passing Ohmu. Raised by the Ohmu, the kitten grew to adulthood while remaining a kitten, gained wisdom and power, and became queen of the Ohmu swarm. That swarm is the assemblers, the linker, and the librarian for each CPU. That is why this assembler is designed so that CPUs can be swapped.

## Features

- **CPU definition packs**: instruction tables, grammar, optimization rules, and structured-condition lowering rules are externalized as per-CPU "definition packs" (JSON). No CPU-specific knowledge is baked into the assembler core. A Z80 pack currently ships (781 instruction definitions).
- **OHM grammar reproduced**: the full Zilog-notation Z80 instruction set, plus OHM-specific notations such as the assignment form (`A=B`), headless calls, and chained 3-operand forms; structured control flow (IF / WHILE / UNTIL / DO / EXIT, `{ }` and `[ ]` blocks); macros (with local labels and recursion cycle detection); conditional assembly ($IF family); modules (PUBLIC / EXTRN), namespaces (`NAMESPACE` and link-time placement), and link-time relocation in the object model and linker.
- **Linker and librarian**: multi-object linking (four placement modes) and a library facility (OHML format) that pulls in only the modules actually referenced. Output formats are raw binary and the S-OS .OBJ format.
- **Dynamic source API**: source text can be passed directly as a string and assembled. The facade is stateless and thread-safe; every call runs an isolated session.
- **Fail-closed design**: grammar elements that cannot be determined from the available evidence are never guessed at; the assembler stops with a diagnostic instead of emitting bytes.

## Status

- Coverage spans everything that can be determined from the OHM-Z80 manual (the grammar canon) and from collation against the original program and surviving period sources. Undetermined synthesis sequences and the like remain undetermined and stop with diagnostics (the remainder awaits a harvesting pass that runs the original in its native environment — "procedure 2").
- Verification: in collation against a surviving period source, a generated image was confirmed to match the period binary exactly over its leading segment.
- All **2,218 tests** in this snapshot pass.

## Segment checks

Traditional is the default. Use `--modern` or `--traditional` on the CLI, or set `AssembleOptions.Mode` to `AssemblyMode.Modern` or `AssemblyMode.Traditional`. An indented `$MODERN` or `$TRADITIONAL` statement overrides that default for the whole source object. Supplying both CLI choices or both source directives is an error. `--strict-namespaces` independently controls name lookup.

The linker reads `SourceObject.Mode` for each input. Modern rejects a public symbol or fixup at an offset outside `0 <= offset < emitted length` and a distance between different segments used as a number. An EQU is a formula. Exporting it (including an automatic namespace export) or using its result can trigger a check. Locally detectable problems produce an assembly warning before the link decision.

Use `--force-traditional` or `LinkOptions.ForceTraditional` to apply Traditional rules for one link. This leaves the objects unchanged. Existing Traditional errors, such as an unrepresentable relocatable export, still apply.

Native OHMO section 8 contains a mode byte (0 Traditional, 1 Modern) followed by length-prefixed UTF-8 name and expression pairs. An empty name identifies a folded numeric use. Traditional objects without deferred expressions omit this section, as do legacy objects. A missing section always means Traditional.

## Building and usage

Requires the .NET 10 SDK.

```sh
dotnet build OhmKitten.sln
dotnet test OhmKitten.sln
```

### As a library (facade API)

```csharp
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;

// Load the Z80 pack (packs/z80/z80.pack.json)
var services = new ServiceCollection();
services.AddCpuAbstraction();
using var provider = services.BuildServiceProvider();
var reader = provider.GetRequiredService<ICpuPackJsonReader>();
var loader = provider.GetRequiredService<ICpuPackLoader>();
var pack = reader.Read(File.ReadAllText("packs/z80/z80.pack.json"));
var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());

// Assemble a dynamically generated source string
using var assembler = OhmAssembler.Create(b => b.AddCpuPack(resolved.Resolved!));
var result = assembler.Facade.Assemble(
    "        ORG $8000\n        LD A,42\n        RET\n");
if (result.Success)
{
    byte[] image = result.Image.ToArray(); // 3E 2A C9
}
```

### Pure Z80 CLI (ohm-kitten-pure)

A command-line assembler for pure standard Z80, excluding OHM-specific syntax extensions.

```sh
ohm-kitten-pure <input.asm> [-o <output.bin>] [options]
ohm-kitten-pure <input.asm> <output.bin> [options]
```

Options: `-o/--output`, `-l/--list`, `-k/--lowercase`, `--encoding <utf-8|shift_jis>`, `--pack <file>`, `--strict-namespaces`, `--org GROUP=ADDRESS`, `--alignment GROUP=N`, `-h/--help`, `-v/--version`.
Exit codes: 0 = success, 1 = assembly diagnostics (no binary is written), 2 = argument or I/O error.

### Release artifacts

- Self-contained builds of the pure CLI (.NET runtime included; no separate installation required) for four platforms: macOS (Apple Silicon) / macOS (Intel) / Windows x64 / Linux x64.
- DLL set: the `OhmKitten.*` assemblies together with the Z80 pack (platform-neutral).

## Reference

See [docs/REFERENCE.md](docs/REFERENCE.md) for the language, CLI, and API reference (in Japanese).

## Credits

OHM-Kitten is a compatible implementation of the Z80 assembler "OHM-Z80".
- OHM-Z80 was developed by Nobuaki Onuki and published in the March 1990 issue of Oh!X magazine; it is an assembler that runs on S-OS.
- The copyright of OHM-Z80 belongs to Nobuaki Onuki. Under the "S-OS Application Freesoft Plan" (a plan carried out in Oh!X magazine in connection with the S-OS "SWORD" MOOK project), copying and distribution of the OHM-Z80 program were permitted while the copyright remained with the author (free-distribution permission confirmed in the planned-contents list in the February 1995 issue of Oh!X).
- OHM-Kitten is an independent reimplementation created for compatibility purposes and is not affiliated with the original author or the publisher.
- The MIT License in this repository applies only to the implementation of OHM-Kitten. It does not apply to OHM-Z80 itself.
Produced by: Director: Poppo / Manager: Kurumi Todo / Implementation: Aki Yukishiro, Pick

## License

MIT License (see [LICENSE](LICENSE)). This license applies only to the implementation of OHM-Kitten; it does not apply to OHM-Z80 itself.
