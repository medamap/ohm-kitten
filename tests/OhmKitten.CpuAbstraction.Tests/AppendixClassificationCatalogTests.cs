using Microsoft.Extensions.DependencyInjection;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;
using Xunit;

namespace OhmKitten.CpuAbstraction.Tests;

public sealed class AppendixClassificationCatalogTests
{
    private static string ShippedZ80ClassificationCatalogPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "packs", "z80", "z80.appendix-classifications.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException(
            "Could not locate packs/z80/z80.appendix-classifications.json from test output directory.");
    }

    private static PackClassificationCatalog LoadShippedZ80Catalog()
    {
        var json = File.ReadAllText(ShippedZ80ClassificationCatalogPath());
        var reader = new PackClassificationCatalogReader();
        return reader.Read(json);
    }

    [Fact]
    public void ShippedZ80Catalog_LoadsCleanlyWithExpectedTableAndCellTotals()
    {
        var catalog = LoadShippedZ80Catalog();

        Assert.Equal(new CpuPackId("Z80"), catalog.PackId);
        Assert.Equal(1, catalog.FormatVersion);
        Assert.Equal("internal-evidence-archive", catalog.SourceArchiveId);
        Assert.Equal("appendix table extraction script (internal tooling, withheld in public export)", catalog.ExtractorScript);
        Assert.Equal(10, catalog.Tables.Count);
        Assert.Equal(1662, catalog.TotalCellCount);
        Assert.Equal(0, catalog.UndeterminedCellCount);
    }

    [Theory]
    [InlineData("ld-8bit", 8, 19, 20, 380)]
    [InlineData("ld-16bit", 16, 8, 9, 72)]
    [InlineData("alu-8bit", 8, 19, 20, 380)]
    [InlineData("and-xor-or-cp-16bit", 16, 8, 9, 72)]
    [InlineData("adc-16bit", 16, 8, 9, 72)]
    [InlineData("add-16bit", 16, 8, 9, 72)]
    [InlineData("sbc-16bit", 16, 8, 9, 72)]
    [InlineData("sub-16bit", 16, 8, 9, 72)]
    [InlineData("ex-8bit", 8, 19, 20, 380)]
    [InlineData("ex-16bit", 16, 9, 10, 90)]
    public void EachAppendixTable_HasMatchingHeadersDimensionsAndCompleteProvenance(
        string tableId,
        int expectedWidthBits,
        int expectedRows,
        int expectedCols,
        int expectedCells)
    {
        var catalog = LoadShippedZ80Catalog();
        var table = catalog.FindTable(tableId);

        Assert.NotNull(table);
        Assert.Equal(expectedWidthBits, table!.OperandWidthBits);
        Assert.Equal(expectedRows, table.RowHeaders.Count);
        Assert.Equal(expectedCols, table.ColHeaders.Count);
        Assert.Equal(expectedCells, table.Cells.Count);
        Assert.True(table.HtmlStartLine > 0 && table.HtmlEndLine > table.HtmlStartLine);

        foreach (var cell in table.Cells)
        {
            Assert.Equal(table.TableId, cell.Provenance.TableId);
            Assert.Equal(cell.RowIndex, cell.Provenance.RowIndex);
            Assert.Equal(cell.ColIndex, cell.Provenance.ColIndex);
            Assert.InRange(cell.Provenance.HtmlLine, table.HtmlStartLine, table.HtmlEndLine);
            Assert.Equal(table.RowHeaders[cell.RowIndex], cell.FirstOperand);
            Assert.Equal(table.ColHeaders[cell.ColIndex], cell.SecondOperand);
        }
    }

    [Fact]
    public void GlobalSymbolAndClassificationDistribution_MatchesHtmlExtraction()
    {
        var catalog = LoadShippedZ80Catalog();
        var allCells = catalog.Tables.SelectMany(t => t.Cells).ToList();

        Assert.Equal(171, allCells.Count(c => c.RawSymbol == "■"));
        Assert.Equal(81, allCells.Count(c => c.RawSymbol == "●"));
        Assert.Equal(3, allCells.Count(c => c.RawSymbol == "○"));
        Assert.Equal(702, allCells.Count(c => c.RawSymbol == "A"));
        Assert.Equal(39, allCells.Count(c => c.RawSymbol == "SP"));
        Assert.Equal(13, allCells.Count(c => c.RawSymbol == "△"));
        Assert.Equal(653, allCells.Count(c => c.RawSymbol == string.Empty));

        // Verify explicit byte-sequence status invariants across all 1,662 cells
        Assert.Equal(171, allCells.Count(c => c.ByteSequenceStatus == ByteSequenceStatus.NativeReferenced));
        Assert.Equal(838, allCells.Count(c => c.ByteSequenceStatus == ByteSequenceStatus.PendingSynthesis));
        Assert.Equal(653, allCells.Count(c => c.ByteSequenceStatus == ByteSequenceStatus.NotApplicable));
        Assert.Equal(0, allCells.Count(c => c.ByteSequenceStatus == ByteSequenceStatus.Unresolved));

        // Every synthesized classification must explicitly be PendingSynthesis (never silently fixed)
        foreach (var cell in allCells)
        {
            if (cell.Classification is InstructionExpansionKind.Clean
                or InstructionExpansionKind.FlagOnly
                or InstructionExpansionKind.ViaA
                or InstructionExpansionKind.ViaStack)
            {
                Assert.Equal(ByteSequenceStatus.PendingSynthesis, cell.ByteSequenceStatus);
            }
            else if (cell.Classification == InstructionExpansionKind.Native)
            {
                Assert.Equal(ByteSequenceStatus.NativeReferenced, cell.ByteSequenceStatus);
            }
            else if (cell.Classification == InstructionExpansionKind.Unsupported)
            {
                Assert.Equal(ByteSequenceStatus.NotApplicable, cell.ByteSequenceStatus);
            }
        }
    }

    [Fact]
    public void Ld8BitTable_HasZeroEmptyCellsAndExpectedLegendCounts()
    {
        var catalog = LoadShippedZ80Catalog();
        var ld8 = catalog.FindTable("ld-8bit")!;

        Assert.Equal(380, ld8.Cells.Count);
        Assert.DoesNotContain(ld8.Cells, c => c.Classification == InstructionExpansionKind.Unsupported);
        Assert.Equal(111, ld8.Cells.Count(c => c.Classification == InstructionExpansionKind.Native));
        Assert.Equal(52, ld8.Cells.Count(c => c.Classification == InstructionExpansionKind.Clean));
        Assert.Equal(217, ld8.Cells.Count(c => c.Classification == InstructionExpansionKind.ViaA));

        // Spot-check representative cells
        Assert.True(catalog.TryResolve("LD", "A", "B", out _, out var abCell, out var abCls, out var abStatus));
        Assert.Equal("■", abCell!.RawSymbol);
        Assert.Equal(InstructionExpansionKind.Native, abCls);
        Assert.Equal(ByteSequenceStatus.NativeReferenced, abStatus);

        Assert.True(catalog.TryResolve("LD", "B", "(BC)", out _, out var bBcCell, out var bBcCls, out var bBcStatus));
        Assert.Equal("A", bBcCell!.RawSymbol);
        Assert.Equal(InstructionExpansionKind.ViaA, bBcCls);
        Assert.Equal(ByteSequenceStatus.PendingSynthesis, bBcStatus);

        Assert.True(catalog.TryResolve("LD", "A", "IXH", out _, out var aIxhCell, out var aIxhCls, out var aIxhStatus));
        Assert.Equal("●", aIxhCell!.RawSymbol);
        Assert.Equal(InstructionExpansionKind.Clean, aIxhCls);
        Assert.Equal(ByteSequenceStatus.PendingSynthesis, aIxhStatus);
    }

    [Fact]
    public void Alu8BitTriangleFootnote_ResolvesViaAForCommutativeAndUnsupportedForSubSbcCp()
    {
        var catalog = LoadShippedZ80Catalog();
        var alu8 = catalog.FindTable("alu-8bit")!;

        Assert.Equal("注) △印は，A印と同じ。ただしSUB/SBC/CP命令では使用不可。", alu8.Note);
        var triangleCells = alu8.Cells.Where(c => c.RawSymbol == "△").ToList();
        Assert.Equal(13, triangleCells.Count);
        Assert.All(triangleCells, c => Assert.Equal("A", c.SecondOperand));

        foreach (var commutative in new[] { "ADD", "ADC", "AND", "XOR", "OR" })
        {
            Assert.True(catalog.TryResolve(commutative, "B", "A", out _, out _, out var cls, out var bs));
            Assert.Equal(InstructionExpansionKind.ViaA, cls);
            Assert.Equal(ByteSequenceStatus.PendingSynthesis, bs);
        }

        foreach (var excluded in new[] { "SUB", "SBC", "CP" })
        {
            Assert.True(catalog.TryResolve(excluded, "B", "A", out _, out _, out var cls, out var bs));
            Assert.Equal(InstructionExpansionKind.Unsupported, cls);
            Assert.Equal(ByteSequenceStatus.NotApplicable, bs);
        }
    }

    [Fact]
    public void EnumeratePendingSynthesis_ProvidesCompleteHarvestQueueForDownstreamSynthesis()
    {
        var catalog = LoadShippedZ80Catalog();
        var pending = catalog.EnumeratePendingSynthesis().ToList();

        // Expanded across all 10 mnemonics: 109 Clean + 3 FlagOnly + 2621 ViaA + 39 ViaStack = 2772
        Assert.Equal(2772, pending.Count);
        Assert.Equal(109, pending.Count(p => p.Classification == InstructionExpansionKind.Clean));
        Assert.Equal(3, pending.Count(p => p.Classification == InstructionExpansionKind.FlagOnly));
        Assert.Equal(2621, pending.Count(p => p.Classification == InstructionExpansionKind.ViaA));
        Assert.Equal(39, pending.Count(p => p.Classification == InstructionExpansionKind.ViaStack));
    }

    [Fact]
    public void ServiceCollection_RegistersPackClassificationCatalogReader()
    {
        var services = new ServiceCollection();
        services.AddCpuAbstraction();
        using var provider = services.BuildServiceProvider();

        var reader = provider.GetService<IPackClassificationCatalogReader>();
        Assert.NotNull(reader);
        Assert.IsType<PackClassificationCatalogReader>(reader);
    }

    [Fact]
    public void Reader_PreservesUndeterminedCellsWithoutGuessing()
    {
        const string json = """
            {
              "packId": "TESTCPU",
              "formatVersion": 1,
              "source": {
                "url": "https://example.invalid/manual.html",
                "webfetchJobId": "test-job",
                "rawHtmlSha256": "0000",
                "extractorScript": "test.py",
                "legendBasis": "test"
              },
              "tables": [
                {
                  "tableId": "t1",
                  "sectionTitle": "TEST",
                  "subtitle": "test",
                  "mnemonics": ["MOV"],
                  "operandWidthBits": 8,
                  "htmlStartLine": 10,
                  "htmlEndLine": 20,
                  "rowHeaders": ["R0"],
                  "colHeaders": ["R1"],
                  "cells": [
                    {
                      "rowIndex": 0,
                      "colIndex": 0,
                      "firstOperand": "R0",
                      "secondOperand": "R1",
                      "rawSymbol": "?",
                      "classification": "Undetermined",
                      "byteSequenceStatus": "Unresolved",
                      "evidenceConfidence": "Unverified",
                      "provenance": {
                        "tableId": "t1",
                        "htmlLine": 15,
                        "rowIndex": 0,
                        "colIndex": 0
                      }
                    }
                  ]
                }
              ]
            }
            """;

        var reader = new PackClassificationCatalogReader();
        var catalog = reader.Read(json);

        Assert.Equal(1, catalog.TotalCellCount);
        Assert.Equal(1, catalog.UndeterminedCellCount);
        Assert.True(catalog.TryResolve("MOV", "R0", "R1", out _, out var cell, out var cls, out var status));
        Assert.Equal(InstructionExpansionKind.Undetermined, cls);
        Assert.Equal(ByteSequenceStatus.Unresolved, status);
        Assert.Equal(EvidenceConfidence.Unverified, cell!.EvidenceConfidence);
        Assert.Empty(catalog.EnumeratePendingSynthesis());
    }
}
