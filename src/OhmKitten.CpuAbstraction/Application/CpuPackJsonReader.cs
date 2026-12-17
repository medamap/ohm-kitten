using System.Globalization;
using System.Text.Json;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// Language-neutral JSON reader for authored CPU definition packs (addendum §2.2).
/// Stateless, thread-safe, and completely CPU-agnostic.
/// </summary>
public sealed class CpuPackJsonReader : ICpuPackJsonReader
{
    public CpuPack Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });

        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("CPU pack JSON root must be an object.");
        }

        var packId = new CpuPackId(GetRequiredString(root, "packId"));
        var formatVersion = GetOptionalInt(root, "formatVersion", CpuPackFormatVersion.Current);
        var basePackId = TryGetString(root, "basePackId", out var baseId) && !string.IsNullOrWhiteSpace(baseId)
            ? new CpuPackId(baseId)
            : (CpuPackId?)null;
        var ownSubset = new CpuSubsetId(GetRequiredString(root, "ownSubset"));
        var addressModel = ReadAddressModel(root);
        var registers = ReadRegisters(root);
        var conditionCodes = ReadConditionCodes(root);
        var subsets = ReadSubsets(root);
        var addressingModes = ReadAddressingModes(root);
        var instructions = ReadInstructions(root);
        var optimizationRules = ReadOptimizationRules(root);
        var branchRules = ReadBranchRules(root);
        var loweringRules = ReadLoweringRules(root);
        var diagnostics = ReadDiagnostics(root);
        var dialectMappings = ReadDialectMappings(root);
        var extendedNotations = ReadExtendedNotations(root);
        var multiOperandMnemonics = ReadStringArray(root, "multiOperandMnemonics");
        var chainedThreeOperandRules = ReadChainedThreeOperandRules(root);
        var verificationKit = ReadVerificationKit(root);

        return new CpuPack(
            packId: packId,
            formatVersion: formatVersion,
            basePackId: basePackId,
            ownSubset: ownSubset,
            addressModel: addressModel,
            registers: registers,
            conditionCodes: conditionCodes,
            subsets: subsets,
            addressingModes: addressingModes,
            instructions: instructions,
            stateVariables: Array.Empty<AssemblerStateVariable>(),
            stateTransitions: Array.Empty<StateTransition>(),
            optimizationRules: optimizationRules,
            branchRules: branchRules,
            loweringRules: loweringRules,
            diagnostics: diagnostics,
            dialectMappings: dialectMappings,
            extendedNotations: extendedNotations,
            delta: Array.Empty<DeltaItem>(),
            verificationKit: verificationKit,
            multiOperandMnemonics: multiOperandMnemonics,
            chainedThreeOperandRules: chainedThreeOperandRules);
    }

    private static AddressModel? ReadAddressModel(JsonElement root)
    {
        if (!root.TryGetProperty("addressModel", out var el) || el.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var addressBits = GetRequiredInt(el, "addressBits");
        var unitBits = GetRequiredInt(el, "unitBits");
        var endianName = GetOptionalString(el, "endianness", "LittleEndian");
        var endianness = endianName switch
        {
            "LittleEndian" => PackEndianness.LittleEndian,
            "BigEndian" => PackEndianness.BigEndian,
            _ => throw new FormatException($"Unsupported endianness '{endianName}'."),
        };
        return new AddressModel(addressBits, unitBits, endianness);
    }

    private static RegisterDefinition[] ReadRegisters(JsonElement root)
    {
        if (!TryGetArray(root, "registers", out var array))
        {
            return Array.Empty<RegisterDefinition>();
        }

        var list = new RegisterDefinition[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var name = GetRequiredString(el, "name");
            var widthBits = GetRequiredInt(el, "widthBits");
            var aliases = ReadStringArray(el, "aliases");
            var code = GetOptionalInt(el, "code", 0);
            list[i++] = new RegisterDefinition(name, widthBits, aliases, code);
        }

        return list;
    }

    private static ConditionCodeDefinition[] ReadConditionCodes(JsonElement root)
    {
        if (!TryGetArray(root, "conditionCodes", out var array))
        {
            return Array.Empty<ConditionCodeDefinition>();
        }

        var list = new ConditionCodeDefinition[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var name = GetRequiredString(el, "name");
            var code = GetOptionalInt(el, "code", 0);
            list[i++] = new ConditionCodeDefinition(name, code);
        }

        return list;
    }

    private static CpuSubsetId[] ReadSubsets(JsonElement root)
    {
        var names = ReadStringArray(root, "subsets");
        var list = new CpuSubsetId[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            list[i] = new CpuSubsetId(names[i]);
        }

        return list;
    }

    private static AddressingModeDefinition[] ReadAddressingModes(JsonElement root)
    {
        if (!TryGetArray(root, "addressingModes", out var array))
        {
            return Array.Empty<AddressingModeDefinition>();
        }

        var list = new AddressingModeDefinition[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var name = GetRequiredString(el, "name");
            var valueKind = ParseEnum<CpuOperandValueKind>(GetRequiredString(el, "valueKind"));
            var notation = ParseEnum<OperandNotationKind>(GetRequiredString(el, "notation"));
            list[i++] = new AddressingModeDefinition(name, valueKind, notation);
        }

        return list;
    }

    private static InstructionDefinition[] ReadInstructions(JsonElement root)
    {
        if (!TryGetArray(root, "instructions", out var array))
        {
            return Array.Empty<InstructionDefinition>();
        }

        var list = new InstructionDefinition[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var mnemonic = GetRequiredString(el, "mnemonic");
            var operands = ReadOperandPatterns(el);
            var encoding = ReadEncodingRule(el);
            var expansion = ReadSynthesisSequence(el, "expansion");
            var subsets = ReadSubsets(el);
            var status = ParseEnum<InstructionStatus>(GetOptionalString(el, "status", nameof(InstructionStatus.Documented)));
            var revisions = ReadRevisions(el);
            var confidence = ParseEnum<EvidenceConfidence>(GetOptionalString(el, "confidence", nameof(EvidenceConfidence.Unverified)));
            var pluginId = TryGetString(el, "encoderPluginId", out var p) ? p : null;
            var evidenceSource = TryGetString(el, "evidenceSource", out var src) ? src : null;

            list[i++] = new InstructionDefinition(
                mnemonic,
                operands,
                encoding,
                expansion,
                subsets,
                status,
                revisions,
                confidence,
                pluginId,
                evidenceSource);
        }

        return list;
    }

    private static OperandPattern[] ReadOperandPatterns(JsonElement instructionEl)
    {
        if (!TryGetArray(instructionEl, "operands", out var array))
        {
            return Array.Empty<OperandPattern>();
        }

        var list = new OperandPattern[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var modeName = GetRequiredString(el, "mode");
            var valueKind = ParseEnum<CpuOperandValueKind>(GetRequiredString(el, "valueKind"));
            var widthBits = GetRequiredInt(el, "widthBits");
            var fixedRegister = TryGetString(el, "fixedRegister", out var r) ? r : null;
            var fixedCondition = TryGetString(el, "fixedCondition", out var c) ? c : null;
            uint? fixedValue = el.TryGetProperty("fixedValue", out var fv) && fv.ValueKind == JsonValueKind.Number
                ? fv.GetUInt32()
                : null;
            list[i++] = new OperandPattern(modeName, valueKind, widthBits, fixedRegister, fixedCondition, fixedValue);
        }

        return list;
    }

    private static EncodingRule ReadEncodingRule(JsonElement instructionEl)
    {
        if (!instructionEl.TryGetProperty("encoding", out var encEl) || encEl.ValueKind != JsonValueKind.Array)
        {
            return new EncodingRule(Array.Empty<EncodingWord>());
        }

        var words = new EncodingWord[encEl.GetArrayLength()];
        var wi = 0;
        foreach (var wordEl in encEl.EnumerateArray())
        {
            if (wordEl.ValueKind == JsonValueKind.Number)
            {
                var fixedByte = wordEl.GetUInt32();
                words[wi++] = new EncodingWord(
                    8,
                    new[] { new EncodingField("opcode", 8, 0, FieldValueSource.Fixed(fixedByte)) },
                    null);
                continue;
            }

            var widthBits = GetOptionalInt(wordEl, "widthBits", 8);
            if (!TryGetArray(wordEl, "fields", out var fieldsEl))
            {
                throw new FormatException("Encoding word object must contain a 'fields' array.");
            }

            var fields = new EncodingField[fieldsEl.GetArrayLength()];
            var fi = 0;
            foreach (var fEl in fieldsEl.EnumerateArray())
            {
                var name = GetRequiredString(fEl, "name");
                var bitWidth = GetRequiredInt(fEl, "bitWidth");
                var bitOffset = GetOptionalInt(fEl, "bitOffset", 0);
                var kind = GetRequiredString(fEl, "source");
                FieldValueSource source = kind switch
                {
                    "fixed" => FieldValueSource.Fixed(GetRequiredUInt(fEl, "value")),
                    "operand" => FieldValueSource.FromOperand(GetRequiredInt(fEl, "operandIndex")),
                    "state" => FieldValueSource.FromState(GetRequiredString(fEl, "stateVariable")),
                    _ => throw new FormatException($"Unknown encoding field source '{kind}'."),
                };
                fields[fi++] = new EncodingField(name, bitWidth, bitOffset, source);
            }

            words[wi++] = new EncodingWord(widthBits, fields, null);
        }

        return new EncodingRule(words);
    }

    private static CpuRevisionId[] ReadRevisions(JsonElement el)
    {
        var names = ReadStringArray(el, "applicableRevisions");
        var list = new CpuRevisionId[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            list[i] = new CpuRevisionId(names[i]);
        }

        return list;
    }

    private static NotationOptimizationRule[] ReadOptimizationRules(JsonElement root)
    {
        if (!TryGetArray(root, "optimizationRules", out var array))
        {
            return Array.Empty<NotationOptimizationRule>();
        }

        var list = new NotationOptimizationRule[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var name = GetRequiredString(el, "name");
            var trigger = ReadInstructionRef(el.GetProperty("trigger"));
            var triggerOperandIndex = GetRequiredInt(el, "triggerOperandIndex");
            var requiredValue = GetRequiredInt(el, "requiredValue");
            var notationEl = el.GetProperty("notation");
            var radix = notationEl.TryGetProperty("radix", out var rx) && rx.ValueKind == JsonValueKind.Number ? rx.GetInt32() : (int?)null;
            var minDigits = notationEl.TryGetProperty("minDigits", out var mn) && mn.ValueKind == JsonValueKind.Number ? mn.GetInt32() : (int?)null;
            var maxDigits = notationEl.TryGetProperty("maxDigits", out var mx) && mx.ValueKind == JsonValueKind.Number ? mx.GetInt32() : (int?)null;
            var hasPrefix = notationEl.TryGetProperty("hasPrefix", out var hp) && hp.ValueKind is JsonValueKind.True or JsonValueKind.False ? hp.GetBoolean() : (bool?)null;
            var hasSuffix = notationEl.TryGetProperty("hasSuffix", out var hs) && hs.ValueKind is JsonValueKind.True or JsonValueKind.False ? hs.GetBoolean() : (bool?)null;
            var replacementExpansion = ReadSynthesisSequence(el, "replacementExpansion");
            var replacement = el.TryGetProperty("replacement", out var repEl) && repEl.ValueKind == JsonValueKind.Object
                ? ReadInstructionRef(repEl)
                : default;
            list[i++] = new NotationOptimizationRule(
                name,
                trigger,
                triggerOperandIndex,
                requiredValue,
                new LiteralNotationCondition(radix, minDigits, maxDigits, hasPrefix, hasSuffix),
                replacement,
                replacementExpansion);
        }

        return list;
    }

    private static InstructionReference ReadInstructionRef(JsonElement el) =>
        new(GetRequiredString(el, "mnemonic"), GetRequiredInt(el, "patternIndex"));

    private static SynthesisSequence? ReadSynthesisSequence(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var seqEl) || seqEl.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (seqEl.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"Property '{propertyName}' must be an object.");
        }

        var effectNote = GetRequiredString(seqEl, "effectNote");
        if (!TryGetArray(seqEl, "steps", out var stepsEl))
        {
            throw new FormatException($"Synthesis sequence '{propertyName}' must contain a 'steps' array.");
        }

        var steps = new SynthesisStep[stepsEl.GetArrayLength()];
        var si = 0;
        foreach (var stepEl in stepsEl.EnumerateArray())
        {
            var target = ReadInstructionRef(stepEl.GetProperty("target"));
            SynthesisArgument[] args;
            if (TryGetArray(stepEl, "arguments", out var argsEl))
            {
                args = new SynthesisArgument[argsEl.GetArrayLength()];
                var ai = 0;
                foreach (var argEl in argsEl.EnumerateArray())
                {
                    var kind = GetRequiredString(argEl, "kind");
                    args[ai++] = kind switch
                    {
                        "outerOperand" => SynthesisArgument.BoundOperand(GetRequiredInt(argEl, "outerOperandIndex")),
                        "fixedRegister" => SynthesisArgument.Register(GetRequiredString(argEl, "register")),
                        "fixedValue" => SynthesisArgument.Value(GetRequiredInt(argEl, "value")),
                        _ => throw new FormatException($"Unknown synthesis argument kind '{kind}'."),
                    };
                }
            }
            else
            {
                args = Array.Empty<SynthesisArgument>();
            }

            steps[si++] = new SynthesisStep(target, args);
        }

        return new SynthesisSequence(steps, effectNote);
    }

    private static ChainedThreeOperandRule[] ReadChainedThreeOperandRules(JsonElement root)
    {
        if (!TryGetArray(root, "chainedThreeOperandRules", out var array))
        {
            return Array.Empty<ChainedThreeOperandRule>();
        }

        var list = new ChainedThreeOperandRule[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var targetMnemonic = GetRequiredString(el, "targetMnemonic");
            var pivotRegisters = ReadStringArray(el, "pivotRegisters");
            list[i++] = new ChainedThreeOperandRule(targetMnemonic, pivotRegisters);
        }

        return list;
    }

    private static BranchRangeRule[] ReadBranchRules(JsonElement root)
    {
        if (!TryGetArray(root, "branchRules", out var array))
        {
            return Array.Empty<BranchRangeRule>();
        }

        var list = new BranchRangeRule[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var branchKind = GetRequiredString(el, "branchKind");
            var minDisp = GetRequiredInt(el, "minDisplacement");
            var maxDisp = GetRequiredInt(el, "maxDisplacement");
            var outOfRange = ParseEnum<BranchOutOfRangeAction>(GetRequiredString(el, "outOfRange"));
            var fallback = TryGetString(el, "fallbackBranchKind", out var fb) ? fb : null;
            list[i++] = new BranchRangeRule(branchKind, minDisp, maxDisp, outOfRange, fallback);
        }

        return list;
    }

    private static CpuDiagnosticDefinition[] ReadDiagnostics(JsonElement root)
    {
        if (!TryGetArray(root, "diagnostics", out var array))
        {
            return Array.Empty<CpuDiagnosticDefinition>();
        }

        var list = new CpuDiagnosticDefinition[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            list[i++] = new CpuDiagnosticDefinition(
                GetRequiredString(el, "code"),
                GetRequiredString(el, "defaultMessage"));
        }

        return list;
    }

    private static DialectMapping[] ReadDialectMappings(JsonElement root)
    {
        if (!TryGetArray(root, "dialectMappings", out var array))
        {
            return Array.Empty<DialectMapping>();
        }

        var list = new DialectMapping[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            list[i++] = new DialectMapping(
                GetRequiredString(el, "spelling"),
                GetRequiredString(el, "canonicalMnemonic"));
        }

        return list;
    }

    private static ExtendedNotationRule[] ReadExtendedNotations(JsonElement root)
    {
        if (!TryGetArray(root, "extendedNotations", out var array))
        {
            return Array.Empty<ExtendedNotationRule>();
        }

        var list = new ExtendedNotationRule[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            list[i++] = new ExtendedNotationRule(
                GetRequiredString(el, "targetMnemonic"),
                ParseEnum<ExtendedNotationSeparator>(GetRequiredString(el, "separator")));
        }

        return list;
    }

    private static PackVerificationKit ReadVerificationKit(JsonElement root)
    {
        if (!TryGetArray(root, "verificationKit", out var array))
        {
            return PackVerificationKit.Empty;
        }

        var cases = new PackConformanceCase[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var caseId = GetRequiredString(el, "caseId");
            var sourceFragment = GetRequiredString(el, "sourceFragment");
            PackBytesExpectation expectedBytes;
            if (el.TryGetProperty("expectedBytes", out var bytesEl) && bytesEl.ValueKind == JsonValueKind.Array)
            {
                var bytes = new byte[bytesEl.GetArrayLength()];
                var bi = 0;
                foreach (var b in bytesEl.EnumerateArray())
                {
                    bytes[bi++] = b.GetByte();
                }

                expectedBytes = PackBytesExpectation.Exact(bytes);
            }
            else
            {
                expectedBytes = PackBytesExpectation.Undetermined();
            }

            var expectedDiagnostics = ReadStringArray(el, "expectedDiagnosticCodes");
            cases[i++] = new PackConformanceCase(caseId, sourceFragment, expectedBytes, expectedDiagnostics);
        }

        return new PackVerificationKit(cases);
    }

    private static ConditionLoweringRule[] ReadLoweringRules(JsonElement root)
    {
        if (!TryGetArray(root, "loweringRules", out var array))
        {
            return Array.Empty<ConditionLoweringRule>();
        }

        var list = new ConditionLoweringRule[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var name = GetRequiredString(el, "name");
            var trigger = ReadLoweringTrigger(el.GetProperty("trigger"));
            var steps = ReadLoweringSteps(el);
            var branchCondition = GetRequiredString(el, "branchCondition");
            var trueBranchCondition = TryGetString(el, "trueBranchCondition", out var tbc) ? tbc : null;
            var relativeBranch = ReadOptionalInstructionReference(el, "relativeBranch");
            var absoluteBranch = ReadOptionalInstructionReference(el, "absoluteBranch");
            var trueRelativeBranch = ReadOptionalInstructionReference(el, "trueRelativeBranch");
            var trueAbsoluteBranch = ReadOptionalInstructionReference(el, "trueAbsoluteBranch");
            var confidence = ParseEnum<EvidenceConfidence>(GetOptionalString(el, "confidence", "Unverified"));
            var evidenceNote = TryGetString(el, "evidenceNote", out var note) ? note : null;
            list[i++] = new ConditionLoweringRule(
                name,
                trigger,
                steps,
                branchCondition,
                relativeBranch,
                absoluteBranch,
                confidence,
                trueBranchCondition,
                evidenceNote,
                trueRelativeBranch,
                trueAbsoluteBranch);
        }

        return list;
    }

    private static ConditionLoweringTrigger ReadLoweringTrigger(JsonElement el)
    {
        var kind = ParseEnum<ConditionLoweringTriggerKind>(GetRequiredString(el, "kind"));
        switch (kind)
        {
            case ConditionLoweringTriggerKind.BareCondition:
                return ConditionLoweringTrigger.BareCondition(GetRequiredString(el, "bareConditionName"));

            case ConditionLoweringTriggerKind.BitTest:
                return ConditionLoweringTrigger.BitTest(
                    ParseEnum<CpuConditionOperator>(GetRequiredString(el, "operator")),
                    GetRequiredUInt(el, "bitCompareValue"),
                    GetOptionalInt(el, "leftWidthBits", 0),
                    TryGetString(el, "leftFixedRegister", out var bitLeftReg) ? bitLeftReg : null,
                    TryGetString(el, "leftMemoryForm", out var bitMem) ? bitMem : null,
                    ReadStringArray(el, "excludedLeftRegisters"));

            case ConditionLoweringTriggerKind.Comparison:
                return ConditionLoweringTrigger.Comparison(
                    ParseEnum<CpuConditionOperator>(GetRequiredString(el, "operator")),
                    GetOptionalInt(el, "leftWidthBits", 0),
                    TryGetString(el, "leftFixedRegister", out var leftReg) ? leftReg : null,
                    TryGetString(el, "leftMemoryForm", out var leftMem) ? leftMem : null,
                    ParseEnum<ConditionLoweringLeftModifier>(GetOptionalString(el, "leftModifier", "None")),
                    ParseEnum<ConditionLoweringRightKind>(GetOptionalString(el, "rightKind", "Immediate")),
                    GetRequiredInt(el, "rightWidthBits"),
                    TryGetString(el, "rightFixedRegister", out var rightReg) ? rightReg : null,
                    TryGetString(el, "rightExcludedRegister", out var rightExcl) ? rightExcl : null,
                    GetOptionalInt(el, "rightImmediateDelta", 0),
                    GetOptionalUInt(el, "forbiddenRightValue"),
                    ReadStringArray(el, "excludedLeftRegisters"));

            default:
                throw new FormatException($"Unknown ConditionLoweringTriggerKind '{kind}'.");
        }
    }

    private static ConditionLoweringStep[] ReadLoweringSteps(JsonElement ruleEl)
    {
        if (!TryGetArray(ruleEl, "checkSteps", out var array))
        {
            return Array.Empty<ConditionLoweringStep>();
        }

        var steps = new ConditionLoweringStep[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var isBranch = el.TryGetProperty("isBranch", out var ib) && ib.ValueKind == JsonValueKind.True;
            var target = isBranch ? (InstructionReference?)null : ReadOptionalInstructionReference(el, "target");
            var chainToNext = el.TryGetProperty("chainToNext", out var cn) && cn.ValueKind == JsonValueKind.True;
            var chainToFallThrough = el.TryGetProperty("chainToFallThrough", out var cf) && cf.ValueKind == JsonValueKind.True;
            var condOverride = TryGetString(el, "branchConditionOverride", out var bco) ? bco : null;
            var stepRel = ReadOptionalInstructionReference(el, "stepRelativeBranch");
            var stepAbs = ReadOptionalInstructionReference(el, "stepAbsoluteBranch");
            var args = ReadLoweringArguments(el);
            steps[i++] = new ConditionLoweringStep(target, args, chainToNext, chainToFallThrough, condOverride, stepRel, stepAbs);
        }

        return steps;
    }

    private static ConditionLoweringArgument[] ReadLoweringArguments(JsonElement stepEl)
    {
        if (!TryGetArray(stepEl, "arguments", out var array))
        {
            return Array.Empty<ConditionLoweringArgument>();
        }

        var args = new ConditionLoweringArgument[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            var kind = ParseEnum<ConditionLoweringArgumentKind>(GetRequiredString(el, "kind"));
            var fixedReg = TryGetString(el, "fixedRegister", out var fr) ? fr : null;
            var fixedImm = GetOptionalUInt(el, "fixedImmediate");
            args[i++] = new ConditionLoweringArgument(kind, fixedReg, fixedImm);
        }

        return args;
    }

    private static InstructionReference? ReadOptionalInstructionReference(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var el) || el.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var mnemonic = GetRequiredString(el, "mnemonic");
        var patternIndex = GetRequiredInt(el, "patternIndex");
        return new InstructionReference(mnemonic, patternIndex);
    }

    private static uint? GetOptionalUInt(JsonElement parent, string propertyName) =>
        parent.TryGetProperty(propertyName, out var el) && el.ValueKind == JsonValueKind.Number
            ? el.GetUInt32()
            : null;

    private static string[] ReadStringArray(JsonElement parent, string propertyName)
    {
        if (!TryGetArray(parent, propertyName, out var array))
        {
            return Array.Empty<string>();
        }

        var list = new string[array.GetArrayLength()];
        var i = 0;
        foreach (var el in array.EnumerateArray())
        {
            list[i++] = el.GetString() ?? string.Empty;
        }

        return list;
    }

    private static bool TryGetArray(JsonElement parent, string propertyName, out JsonElement array)
    {
        if (parent.TryGetProperty(propertyName, out array) && array.ValueKind == JsonValueKind.Array)
        {
            return true;
        }

        array = default;
        return false;
    }

    private static bool TryGetString(JsonElement parent, string propertyName, out string? value)
    {
        if (parent.TryGetProperty(propertyName, out var el) && el.ValueKind == JsonValueKind.String)
        {
            value = el.GetString();
            return true;
        }

        value = null;
        return false;
    }

    private static string GetRequiredString(JsonElement parent, string propertyName)
    {
        if (!TryGetString(parent, propertyName, out var value) || value is null)
        {
            throw new FormatException($"Missing required string property '{propertyName}'.");
        }

        return value;
    }

    private static string GetOptionalString(JsonElement parent, string propertyName, string fallback) =>
        TryGetString(parent, propertyName, out var value) && value is not null ? value : fallback;

    private static int GetRequiredInt(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var el) || el.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Missing required integer property '{propertyName}'.");
        }

        return el.GetInt32();
    }

    private static uint GetRequiredUInt(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var el) || el.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Missing required unsigned integer property '{propertyName}'.");
        }

        return el.GetUInt32();
    }

    private static int GetOptionalInt(JsonElement parent, string propertyName, int fallback) =>
        parent.TryGetProperty(propertyName, out var el) && el.ValueKind == JsonValueKind.Number
            ? el.GetInt32()
            : fallback;

    private static TEnum ParseEnum<TEnum>(string value)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse<TEnum>(value, ignoreCase: false, out var parsed))
        {
            throw new FormatException($"Unknown {typeof(TEnum).Name} value '{value}'.");
        }

        return parsed;
    }
}
