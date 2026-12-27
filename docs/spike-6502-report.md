# OHM-0033 • 6502 CPU-pack spike

**The encoder carries all six forms. The grammar cannot select the five LDA forms under a single mnemonic.** The loader rejects that definition before any source reaches the parser. The explicit spellings below isolate encoding from this failure. They are experimental pack syntax only. Native LDA assembly remains blocked.

## Reproduction

Run `D:\dotnet10\dotnet.exe test OhmKitten.sln --no-restore` with restored dependencies. The full run passed 2,311 tests (2,301 unchanged plus 10 spike cases), zero failures or skips.

`tests/OhmKitten.Composition.Tests/Mos6502SpikeTests.cs` reads `packs/6502/6502.pack.json` and calls `CpuPackAssemblerFactory.Create` in `src/OhmKitten.Composition/CpuPackAssemblerFactory.cs`. This uses ICpuPackJsonReader.Read, ICpuPackLoader.Resolve and AddCpuPack. Every byte assertion uses OhmAssembler.Assemble with CpuId("6502") and compares the whole image. No source translation, shared edits or Z80 changes are involved.

Each single-line test starts with ` ORG $8000`. The middle column gives the actual input following that directive.

| Intended form | Verified input | Image (hex) |
|---|---|---|
| LDA #$42 | LDAI $42 | A9 42 |
| LDA $42 | LDAZ $42 | A5 42 |
| LDA $42,X | LDAZ $42,X | B5 42 |
| LDA $1234 | LDAA $1234 | AD 34 12 |
| LDA $1234,X | LDAA $1234,X | BD 34 12 |
| Forced absolute at $42 | LDAA $42 | AD 42 00 |
| NOP | NOP | EA |

The mixed program exercises the top of zero page and a low absolute address.

```asm
 ORG $8000
 LDAI $80
 LDAZ $FF
 LDAZ $42,X
 LDAA $0042
 LDAA $1234,X
 NOP
```

Verified image (13 bytes) `A9 80 A5 FF B5 42 AD 42 00 BD 34 12 EA`.

## CpuAbstraction findings

Paths below are relative to `src/OhmKitten.CpuAbstraction/`.

- **Encoding fits.** The JSON address model selects 16-bit addresses, 8-bit units and LittleEndian. In `Application/PackEncoder.cs`, PackEncoder handles the literal opcode and operand field at index 0. The pack pairs an 8- or 16-bit operand pattern with a field of the same width. The two $42 address tests show the extra high byte even when zero. NOP uses an empty operand list and one constant byte.
- **The index fits as a second operand.** `Domain/AddressingModeDefinition.cs` supplies a value kind and notation. A register pattern fixed to X distinguishes indexed from plain input by arity. X contributes no field. B5 and BD already encode the indexing choice. The address itself uses Immediate notation with Address value kind because this notation accepts bare expressions.
- **Mode names and width do not select patterns.** LoaderRejectsTheFivePatternsUnderOneMnemonic changes only the five heads to LDA in memory. ICpuPackLoader.Resolve via the factory reports indistinguishable patterns 0/1 (immediate versus zero page), 0/3 (immediate versus absolute) and 2/4 (both indexed widths). In `Application/PackStatementParser.cs`, PositionCompatible accepts both Integer and Address for a bare Immediate without checking literal width. TryMatchCandidates ranks fixed registers, conditions and values. Both indexed patterns fix the same X. No choice based on address range or digit count is expressed here.
- **The immediate marker is a separate gap.** Even with the immediate pattern isolated, `LDAI #$42` produces `Undef label: '#$42' is referenced but never defined.` PackStatementParser.TryParseLiteral recognizes the dollar prefix but has no hash-immediate form. Removing the hash gives A9 42.
- **Written form (§5.4) matters.** $42 and $0042 have equal values. Using digit count to request zero page versus absolute would preserve a size choice that numeric value alone loses. TryParseLiteral retains the spelling, radix and digit count in CpuOperandLiteral. The matching logic above cannot use that distinction. `Domain/NotationOptimizationRule.cs` requires an exact RequiredValue and removes the trigger operand on replacement. It does not provide general width selection that retains an arbitrary address. In this experiment the explicit head controls width, as shown by both LDAA $42 and LDAA $0042 emitting AD 42 00. No automatic shortening or symbol sizing was proved.

## Sizing a documented NMOS 6502 pack

Using the [6502 opcode matrix](https://www.masswerk.at/6502/6502_instruction_set.html) and [The Visible Computer, chapter 9](https://mirrors.apple2.org.za/ftp.apple.asimov.net/documentation/programming/6502assembly/The%20Visible%20Computer-6502%20Manual.pdf#page=61), exclude undocumented opcodes and CMOS extensions.

- 56 mnemonics, 2 exercised, **54 untouched**. LDA still needs absolute,Y, (zero page,X) and (zero page),Y. Documented NOP is covered.
- 151 documented opcodes, 6 encoded, **145 remaining** including those three LDA forms.
- Counting accumulator separately from implied and X separately from Y gives 13 addressing forms. Six exercised leaves **seven untouched** — accumulator, relative, zero page,Y, absolute,Y, indirect, indexed indirect and indirect indexed.

These counts measure encoding coverage. Estimate native operand selection and hash syntax separately. The five LDA encodings still need native-source acceptance tests once those gaps are resolved.
