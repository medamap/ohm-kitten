using System.Text.Json;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// Language-neutral JSON reader for appendix instruction classification catalogs.
/// Stateless, thread-safe, and completely CPU-agnostic.
/// </summary>
public sealed class PackClassificationCatalogReader : IPackClassificationCatalogReader
{
    public PackClassificationCatalog Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });

        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Classification catalog JSON root must be an object.");
        }

        var packId = new CpuPackId(GetRequiredString(root, "packId"));
        var formatVersion = GetRequiredInt(root, "formatVersion");
        var source = GetRequiredObject(root, "source");
        var sourceUrl = GetRequiredString(source, "url");
        var sourceArchiveId = GetRequiredString(source, "webfetchJobId");
        var sourceSha256 = GetRequiredString(source, "rawHtmlSha256");
        var extractorScript = GetRequiredString(source, "extractorScript");
        var legendBasis = GetRequiredString(source, "legendBasis");

        var tablesElement = GetRequiredArray(root, "tables");
        var tables = new InstructionClassificationTable[tablesElement.GetArrayLength()];
        var tIndex = 0;
        foreach (var tblEl in tablesElement.EnumerateArray())
        {
            tables[tIndex++] = ReadTable(tblEl);
        }

        return new PackClassificationCatalog(
            packId: packId,
            formatVersion: formatVersion,
            sourceUrl: sourceUrl,
            sourceArchiveId: sourceArchiveId,
            sourceSha256: sourceSha256,
            extractorScript: extractorScript,
            legendBasis: legendBasis,
            tables: tables);
    }

    private static InstructionClassificationTable ReadTable(JsonElement tblEl)
    {
        var tableId = GetRequiredString(tblEl, "tableId");
        var sectionTitle = GetRequiredString(tblEl, "sectionTitle");
        var subtitle = GetRequiredString(tblEl, "subtitle");
        var mnemonics = ReadStringArray(GetRequiredArray(tblEl, "mnemonics"));
        var operandWidthBits = GetRequiredInt(tblEl, "operandWidthBits");
        var htmlStartLine = GetRequiredInt(tblEl, "htmlStartLine");
        var htmlEndLine = GetRequiredInt(tblEl, "htmlEndLine");
        var rowHeaders = ReadStringArray(GetRequiredArray(tblEl, "rowHeaders"));
        var colHeaders = ReadStringArray(GetRequiredArray(tblEl, "colHeaders"));
        var note = tblEl.TryGetProperty("note", out var noteEl) && noteEl.ValueKind == JsonValueKind.String
            ? noteEl.GetString()
            : null;

        var cellsEl = GetRequiredArray(tblEl, "cells");
        var cells = new InstructionClassificationCell[cellsEl.GetArrayLength()];
        var cIndex = 0;
        foreach (var cellEl in cellsEl.EnumerateArray())
        {
            cells[cIndex++] = ReadCell(cellEl);
        }

        return new InstructionClassificationTable(
            tableId: tableId,
            sectionTitle: sectionTitle,
            subtitle: subtitle,
            mnemonics: mnemonics,
            operandWidthBits: operandWidthBits,
            htmlStartLine: htmlStartLine,
            htmlEndLine: htmlEndLine,
            rowHeaders: rowHeaders,
            colHeaders: colHeaders,
            cells: cells,
            note: note);
    }

    private static InstructionClassificationCell ReadCell(JsonElement cellEl)
    {
        var rowIndex = GetRequiredInt(cellEl, "rowIndex");
        var colIndex = GetRequiredInt(cellEl, "colIndex");
        var firstOperand = GetRequiredString(cellEl, "firstOperand");
        var secondOperand = GetRequiredString(cellEl, "secondOperand");
        var rawSymbol = GetRequiredStringAllowEmpty(cellEl, "rawSymbol");
        var classification = ParseExpansionKind(GetRequiredString(cellEl, "classification"));
        var byteStatus = ParseByteSequenceStatus(GetRequiredString(cellEl, "byteSequenceStatus"));
        var confidence = ParseEvidenceConfidence(GetRequiredString(cellEl, "evidenceConfidence"));

        var provEl = GetRequiredObject(cellEl, "provenance");
        var provenance = new ClassificationTableProvenance(
            TableId: GetRequiredString(provEl, "tableId"),
            HtmlLine: GetRequiredInt(provEl, "htmlLine"),
            RowIndex: GetRequiredInt(provEl, "rowIndex"),
            ColIndex: GetRequiredInt(provEl, "colIndex"));

        ClassificationMnemonicOverride[]? overrides = null;
        if (cellEl.TryGetProperty("mnemonicOverrides", out var ovEl) && ovEl.ValueKind == JsonValueKind.Array)
        {
            overrides = new ClassificationMnemonicOverride[ovEl.GetArrayLength()];
            var i = 0;
            foreach (var item in ovEl.EnumerateArray())
            {
                overrides[i++] = new ClassificationMnemonicOverride(
                    Mnemonic: GetRequiredString(item, "mnemonic"),
                    Classification: ParseExpansionKind(GetRequiredString(item, "classification")),
                    ByteSequenceStatus: ParseByteSequenceStatus(GetRequiredString(item, "byteSequenceStatus")));
            }
        }

        return new InstructionClassificationCell(
            rowIndex: rowIndex,
            colIndex: colIndex,
            firstOperand: firstOperand,
            secondOperand: secondOperand,
            rawSymbol: rawSymbol,
            classification: classification,
            byteSequenceStatus: byteStatus,
            evidenceConfidence: confidence,
            provenance: provenance,
            mnemonicOverrides: overrides);
    }

    private static InstructionExpansionKind ParseExpansionKind(string value) =>
        value switch
        {
            "Native" => InstructionExpansionKind.Native,
            "Clean" => InstructionExpansionKind.Clean,
            "FlagOnly" => InstructionExpansionKind.FlagOnly,
            "ViaA" => InstructionExpansionKind.ViaA,
            "ViaStack" => InstructionExpansionKind.ViaStack,
            "Unsupported" => InstructionExpansionKind.Unsupported,
            "Undetermined" => InstructionExpansionKind.Undetermined,
            _ => throw new FormatException($"Unknown InstructionExpansionKind '{value}'."),
        };

    private static ByteSequenceStatus ParseByteSequenceStatus(string value) =>
        value switch
        {
            "NotApplicable" => ByteSequenceStatus.NotApplicable,
            "NativeReferenced" => ByteSequenceStatus.NativeReferenced,
            "PendingSynthesis" => ByteSequenceStatus.PendingSynthesis,
            "Unresolved" => ByteSequenceStatus.Unresolved,
            _ => throw new FormatException($"Unknown ByteSequenceStatus '{value}'."),
        };

    private static EvidenceConfidence ParseEvidenceConfidence(string value) =>
        value switch
        {
            "Unverified" => EvidenceConfidence.Unverified,
            "SingleSource" => EvidenceConfidence.SingleSource,
            "Corroborated" => EvidenceConfidence.Corroborated,
            "Documented" => EvidenceConfidence.Documented,
            _ => throw new FormatException($"Unknown EvidenceConfidence '{value}'."),
        };

    private static JsonElement GetRequiredObject(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"Required JSON object property '{name}' is missing or invalid.");
        }

        return el;
    }

    private static JsonElement GetRequiredArray(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"Required JSON array property '{name}' is missing or invalid.");
        }

        return el;
    }

    private static string GetRequiredString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Required JSON string property '{name}' is missing or invalid.");
        }

        var value = el.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException($"Required JSON string property '{name}' must not be empty.");
        }

        return value;
    }

    private static string GetRequiredStringAllowEmpty(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Required JSON string property '{name}' is missing or invalid.");
        }

        return el.GetString() ?? string.Empty;
    }

    private static int GetRequiredInt(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Number || !el.TryGetInt32(out var value))
        {
            throw new FormatException($"Required JSON integer property '{name}' is missing or invalid.");
        }

        return value;
    }

    private static string[] ReadStringArray(JsonElement array)
    {
        var result = new string[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.String)
            {
                throw new FormatException("Expected string element in JSON array.");
            }

            result[i++] = el.GetString() ?? string.Empty;
        }

        return result;
    }
}
