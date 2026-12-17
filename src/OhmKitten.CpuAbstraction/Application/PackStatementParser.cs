using System.Globalization;
using OhmKitten.Common.Domain;
using OhmKitten.CpuAbstraction.Domain;

namespace OhmKitten.CpuAbstraction.Application;

/// <summary>
/// The generic pack-driven statement parser: the first
/// <see cref="IPackStatementParser"/> implementation. Splits one statement into
/// its mnemonic head and comma-separated operand items, resolves the mnemonic
/// through the pack dialect mappings and instruction table, classifies each
/// item against the pack register/condition tables and the evidenced literal
/// notations, and matches the item list against the mnemonic instruction
/// patterns by arity, notation shape, value kind, register width, and fixed
/// registers. A statement whose head names no mnemonic but carries a
/// pack-declared extended-notation separator parses headlessly: the whole
/// statement splits on that separator and matches the rule target patterns.
/// Stateless and thread-safe; diagnostics carry no source location
/// because the contract takes bare text and the session re-anchors positions
/// through provenance.
/// </summary>
internal sealed class PackStatementParser : IPackStatementParser
{
    private const string SyntaxErrorCode = "OHM-SYN-001";
    private const string SyntaxErrorMessage = "Syntax error";
    private const string IllegalRegisterCode = "OHM-GEN-005";
    private const string IllegalRegisterMessage = "Illegal register";

    public PackStatementParseResult ParseStatement(
        string statementText,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        PackStatementParserOptions options)
    {
        ArgumentNullException.ThrowIfNull(statementText);
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(state);

        // The basic grammar carries no state-dependent syntax: no pack table
        // selects mnemonics or notations by assembler state, so the state only
        // passes through this contract toward the encoder and lowering stages.

        var text = statementText;
        var start = 0;
        while (start < text.Length && IsTrivia(text[start]))
        {
            start++;
        }

        var end = text.Length;
        while (end > start && IsTrivia(text[end - 1]))
        {
            end--;
        }

        if (start >= end)
        {
            return Fail(SyntaxError("a statement needs a mnemonic."));
        }

        if (IsAllNul(text, start, end))
        {
            return Fail(SyntaxError("unexpected NUL byte (0x00) (file padding)."));
        }

        var headEnd = start;
        while (headEnd < end && !IsTrivia(text[headEnd]))
        {
            headEnd++;
        }

        var head = text.Substring(start, headEnd - start);
        if (head.IndexOf('\0') >= 0)
        {
            return Fail(SyntaxError("unexpected NUL byte (0x00) in mnemonic."));
        }
        var canonical = ResolveCanonical(pack, head, options);
        var candidates = new List<int>();
        for (var index = 0; index < pack.Instructions.Count; index++)
        {
            var definition = pack.Instructions[index];
            if (definition is not null && NameMatches(definition.Mnemonic, canonical, options))
            {
                candidates.Add(index);
            }
        }

        if (candidates.Count == 0)
        {
            if (TryHeadlessSeparator(pack, head, out var headlessSeparator))
            {
                if (!options.AllowExtendedSyntax)
                {
                    return Fail(SyntaxError(string.Concat(
                        "extended notation ('", SeparatorChar(headlessSeparator), "' form) is not allowed in standard syntax mode.")));
                }

                return ParseHeadless(text, start, end, statementText, pack, state, options, headlessSeparator);
            }

            if (!options.AllowLowerCaseMnemonics && WouldMatchIgnoringCase(pack, head))
            {
                return Fail(SyntaxError(string.Concat(
                    "unknown mnemonic '", head, "'; lowercase spellings need the K switch.")));
            }

            return Fail(SyntaxError(string.Concat("unknown mnemonic '", head, "'.")));
        }

        var regionStart = headEnd;
        while (regionStart < end && IsTrivia(text[regionStart]))
        {
            regionStart++;
        }

        if (regionStart < end && IsMultiOperandMnemonic(pack, canonical) && ContainsTopLevelMultiSeparator(text, regionStart, end))
        {
            if (!options.AllowExtendedSyntax)
            {
                return Fail(SyntaxError(string.Concat(
                    "multi-operand shorthand for '", canonical, "' is not allowed in standard syntax mode.")));
            }

            return ParseMultiOperand(text, regionStart, end, statementText, pack, candidates, options);
        }

        var itemTexts = new List<string>();
        if (regionStart < end
            && !SplitOperands(text, regionStart, end, ',', itemTexts, out var splitDetail))
        {
            return Fail(SyntaxError(splitDetail));
        }

        var items = new List<ClassifiedItem>();
        for (var index = 0; index < itemTexts.Count; index++)
        {
            if (!TryClassify(pack, itemTexts[index], options, out var item, out var error))
            {
                return Fail(error!.Value);
            }

            items.Add(item!);
        }

        var match = TryMatchCandidates(pack, candidates, items, statementText, out var node);
        if (match == MatchOutcome.Matched)
        {
            return new PackStatementParseResult(node, Array.Empty<Diagnostic>());
        }

        if (match == MatchOutcome.Ambiguous)
        {
            return Fail(SyntaxError(string.Concat(
                "ambiguous operand pattern for '", pack.Instructions[candidates[0]]!.Mnemonic, "'.")));
        }

        if (items.Count == 3
            && TryParseChainedThreeOperand(pack, pack.Instructions[candidates[0]]!.Mnemonic, candidates, items, statementText, out var chainedResult))
        {
            if (!options.AllowExtendedSyntax)
            {
                return Fail(SyntaxError(string.Concat(
                    "chained three-operand shorthand for '", pack.Instructions[candidates[0]]!.Mnemonic, "' is not allowed in standard syntax mode.")));
            }

            return chainedResult!;
        }

        return Fail(Mismatch(pack, candidates, items));
    }

    private static bool IsMultiOperandMnemonic(ResolvedCpuPack pack, string canonical)
    {
        for (var index = 0; index < pack.MultiOperandMnemonics.Count; index++)
        {
            if (AsciiMnemonic.Equals(pack.MultiOperandMnemonics[index], canonical))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryParseChainedThreeOperand(
        ResolvedCpuPack pack,
        string targetMnemonic,
        List<int> candidates,
        List<ClassifiedItem> items,
        string statementText,
        out PackStatementParseResult? result)
    {
        result = null;
        if (items.Count != 3 || items[1].Shape != ItemShape.Bare || items[1].Register is null)
        {
            return false;
        }

        ChainedThreeOperandRule? matchedRule = null;
        for (var index = 0; index < pack.ChainedThreeOperandRules.Count; index++)
        {
            var candidate = pack.ChainedThreeOperandRules[index];
            if (candidate is not null
                && AsciiMnemonic.Equals(candidate.TargetMnemonic, targetMnemonic)
                && candidate.ContainsPivotRegister(items[1].Register!.Name))
            {
                matchedRule = candidate;
                break;
            }
        }

        if (matchedRule is null)
        {
            return false;
        }

        // First assign op3 -> op2, then assign op2 -> op1 (pack-declared chained 3-operand order).
        var firstPair = new List<ClassifiedItem>(2) { items[1], items[2] };
        var secondPair = new List<ClassifiedItem>(2) { items[0], items[1] };

        var firstMatch = TryMatchCandidates(pack, candidates, firstPair, statementText, out var firstNode);
        if (firstMatch != MatchOutcome.Matched || firstNode is null)
        {
            result = firstMatch == MatchOutcome.Ambiguous
                ? Fail(SyntaxError(string.Concat("ambiguous operand pattern for '", targetMnemonic, "'.")))
                : Fail(Mismatch(pack, candidates, firstPair));
            return true;
        }

        var secondMatch = TryMatchCandidates(pack, candidates, secondPair, statementText, out var secondNode);
        if (secondMatch != MatchOutcome.Matched || secondNode is null)
        {
            result = secondMatch == MatchOutcome.Ambiguous
                ? Fail(SyntaxError(string.Concat("ambiguous operand pattern for '", targetMnemonic, "'.")))
                : Fail(Mismatch(pack, candidates, secondPair));
            return true;
        }

        result = PackStatementParseResult.FromNodes(new[] { firstNode, secondNode }, Array.Empty<Diagnostic>());
        return true;
    }

    private static bool ContainsTopLevelMultiSeparator(string text, int from, int to)
    {
        var depth = 0;
        var quote = '\0';
        for (var position = from; position < to; position++)
        {
            var current = text[position];
            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (current == '"' || (current == '\'' && (position == from || !char.IsAsciiLetterOrDigit(text[position - 1]))))
            {
                quote = current;
                continue;
            }

            if (current == '(')
            {
                depth++;
            }
            else if (current == ')')
            {
                if (depth > 0)
                {
                    depth--;
                }
            }
            else if (depth == 0 && (current == ',' || current == '/'))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SplitMultiOperands(
        string text,
        int from,
        int to,
        List<string> items,
        out string detail)
    {
        detail = string.Empty;
        var depth = 0;
        var quote = '\0';
        var itemStart = from;
        for (var position = from; position < to; position++)
        {
            var current = text[position];
            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (current == '"' || (current == '\'' && (position == from || !char.IsAsciiLetterOrDigit(text[position - 1]))))
            {
                quote = current;
                continue;
            }

            if (current == '(')
            {
                depth++;
            }
            else if (current == ')')
            {
                depth--;
                if (depth < 0)
                {
                    detail = "unbalanced parentheses: a closing parenthesis has no opener.";
                    return false;
                }
            }
            else if (depth == 0 && (current == ',' || current == '/'))
            {
                if (!AddItem(text, itemStart, position, items, out detail))
                {
                    return false;
                }

                itemStart = position + 1;
            }
        }

        if (depth > 0)
        {
            detail = "unbalanced parentheses: a closing parenthesis is missing.";
            return false;
        }

        return AddItem(text, itemStart, to, items, out detail);
    }

    private static PackStatementParseResult ParseMultiOperand(
        string text,
        int regionStart,
        int end,
        string statementText,
        ResolvedCpuPack pack,
        List<int> candidates,
        PackStatementParserOptions options)
    {
        var itemTexts = new List<string>();
        if (!SplitMultiOperands(text, regionStart, end, itemTexts, out var splitDetail))
        {
            return Fail(SyntaxError(splitDetail));
        }

        var nodes = new List<CpuInstructionNode>(itemTexts.Count);
        for (var index = 0; index < itemTexts.Count; index++)
        {
            if (!TryClassify(pack, itemTexts[index], options, out var item, out var error))
            {
                return Fail(error!.Value);
            }

            var single = new List<ClassifiedItem>(1) { item! };
            var match = TryMatchCandidates(pack, candidates, single, statementText, out var node);
            if (match == MatchOutcome.Matched && node is not null)
            {
                nodes.Add(node);
                continue;
            }

            if (match == MatchOutcome.Ambiguous)
            {
                return Fail(SyntaxError(string.Concat(
                    "ambiguous operand pattern for '", pack.Instructions[candidates[0]]!.Mnemonic, "'.")));
            }

            return Fail(Mismatch(pack, candidates, single));
        }

        return PackStatementParseResult.FromNodes(nodes, Array.Empty<Diagnostic>());
    }

    private PackStatementParseResult ParseHeadless(
        string text,
        int from,
        int to,
        string statementText,
        ResolvedCpuPack pack,
        CpuAssemblyState state,
        PackStatementParserOptions options,
        ExtendedNotationSeparator separator)
    {
        // The state passes through untouched here as on the headed path: no
        // pack table selects extended notations by assembler state.
        _ = state;

        var itemTexts = new List<string>();
        if (!SplitOperands(text, from, to, SeparatorChar(separator), itemTexts, out var splitDetail))
        {
            return Fail(SyntaxError(splitDetail));
        }

        var items = new List<ClassifiedItem>();
        for (var index = 0; index < itemTexts.Count; index++)
        {
            if (!TryClassify(pack, itemTexts[index], options, out var item, out var error))
            {
                return Fail(error!.Value);
            }

            items.Add(item!);
        }

        List<int>? firstTargets = null;
        for (var rule = 0; rule < pack.ExtendedNotations.Count; rule++)
        {
            var notation = pack.ExtendedNotations[rule];
            if (notation is null || notation.Separator != separator)
            {
                continue;
            }

            var targets = new List<int>();
            for (var index = 0; index < pack.Instructions.Count; index++)
            {
                var definition = pack.Instructions[index];
                if (definition is not null && AsciiMnemonic.Equals(definition.Mnemonic, notation.TargetMnemonic))
                {
                    targets.Add(index);
                }
            }

            if (targets.Count == 0)
            {
                continue;
            }

            firstTargets ??= targets;
            var match = TryMatchCandidates(pack, targets, items, statementText, out var node);
            if (match == MatchOutcome.Matched)
            {
                return new PackStatementParseResult(node, Array.Empty<Diagnostic>());
            }

            if (match == MatchOutcome.Ambiguous)
            {
                return Fail(SyntaxError(string.Concat(
                    "ambiguous operand pattern for '", pack.Instructions[targets[0]]!.Mnemonic, "'.")));
            }

            if (items.Count == 3
                && TryParseChainedThreeOperand(pack, notation.TargetMnemonic, targets, items, statementText, out var chainedResult))
            {
                return chainedResult!;
            }
        }

        if (firstTargets is null)
        {
            // Only a hand-built pack reaches here: the loader rejects rules
            // whose target has no instruction definitions.
            return Fail(SyntaxError(string.Concat(
                "no extended notation matches '", text.Substring(from, to - from), "'.")));
        }

        return Fail(Mismatch(pack, firstTargets, items));
    }

    private static bool TryHeadlessSeparator(ResolvedCpuPack pack, string head, out ExtendedNotationSeparator separator)
    {
        var wantsEquals = false;
        var wantsComma = false;
        for (var index = 0; index < pack.ExtendedNotations.Count; index++)
        {
            var notation = pack.ExtendedNotations[index];
            if (notation is null)
            {
                continue;
            }

            if (notation.Separator == ExtendedNotationSeparator.Equals)
            {
                wantsEquals = true;
            }
            else
            {
                wantsComma = true;
            }
        }

        // '=' wins when the head carries both separators and both rules exist;
        // the priority is fixed so the routing stays deterministic.
        if (wantsEquals && HeadContains(head, '='))
        {
            separator = ExtendedNotationSeparator.Equals;
            return true;
        }

        if (wantsComma && HeadContains(head, ','))
        {
            separator = ExtendedNotationSeparator.Comma;
            return true;
        }

        separator = ExtendedNotationSeparator.Equals;
        return false;
    }

    private static bool HeadContains(string head, char separator)
    {
        for (var index = 0; index < head.Length; index++)
        {
            if (head[index] == separator)
            {
                return true;
            }
        }

        return false;
    }

    private static char SeparatorChar(ExtendedNotationSeparator separator) =>
        separator == ExtendedNotationSeparator.Comma ? ',' : '=';

    private static MatchOutcome TryMatchCandidates(
        ResolvedCpuPack pack,
        List<int> candidates,
        List<ClassifiedItem> items,
        string statementText,
        out CpuInstructionNode? node)
    {
        node = null;
        var bestSlot = -1;
        var bestSpecificity = -1;
        var bestCount = 0;
        AddressingModeDefinition?[]? bestModes = null;

        for (var candidate = 0; candidate < candidates.Count; candidate++)
        {
            var slot = candidates[candidate];
            var definition = pack.Instructions[slot]!;
            if (definition.Operands.Count != items.Count)
            {
                continue;
            }

            var modes = new AddressingModeDefinition?[definition.Operands.Count];
            var compatible = true;
            var specificity = 0;
            for (var position = 0; position < items.Count; position++)
            {
                var pattern = definition.Operands[position];
                if (!pack.TryFindAddressingMode(pattern.ModeName, out var mode)
                    || mode is null
                    || !PositionCompatible(pattern, mode, items[position]))
                {
                    compatible = false;
                    break;
                }

                if (pattern.FixedRegister is not null || pattern.FixedCondition is not null || pattern.FixedValue.HasValue)
                {
                    specificity++;
                }

                modes[position] = mode;
            }

            if (!compatible)
            {
                continue;
            }

            if (specificity > bestSpecificity)
            {
                bestSlot = slot;
                bestSpecificity = specificity;
                bestCount = 1;
                bestModes = modes;
            }
            else if (specificity == bestSpecificity)
            {
                bestCount++;
            }
        }

        if (bestCount == 0)
        {
            return MatchOutcome.None;
        }

        if (bestCount > 1)
        {
            return MatchOutcome.Ambiguous;
        }

        var matched = pack.Instructions[bestSlot]!;
        var operands = new CpuOperand[items.Count];
        for (var position = 0; position < items.Count; position++)
        {
            operands[position] = BuildOperand(items[position], bestModes![position]!);
        }

        node = new CpuInstructionNode(
            new InstructionReference(matched.Mnemonic, OccurrenceOf(pack, bestSlot)),
            operands,
            statementText);
        return MatchOutcome.Matched;
    }

    private static string ResolveCanonical(ResolvedCpuPack pack, string head, PackStatementParserOptions options)
    {
        for (var index = 0; index < pack.DialectMappings.Count; index++)
        {
            var mapping = pack.DialectMappings[index];
            if (mapping is not null && NameMatches(mapping.Spelling, head, options))
            {
                return mapping.CanonicalMnemonic;
            }
        }

        return head;
    }

    private static bool NameMatches(string packSpelling, string text, PackStatementParserOptions options) =>
        options.AllowLowerCaseMnemonics
            ? AsciiMnemonic.Equals(packSpelling, text)
            : AsciiMnemonic.EqualsExact(packSpelling, text);

    private static bool WouldMatchIgnoringCase(ResolvedCpuPack pack, string head)
    {
        for (var index = 0; index < pack.DialectMappings.Count; index++)
        {
            var mapping = pack.DialectMappings[index];
            if (mapping is not null && AsciiMnemonic.Equals(mapping.Spelling, head))
            {
                return true;
            }
        }

        for (var index = 0; index < pack.Instructions.Count; index++)
        {
            var definition = pack.Instructions[index];
            if (definition is not null && AsciiMnemonic.Equals(definition.Mnemonic, head))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SplitOperands(
        string text,
        int from,
        int to,
        char separator,
        List<string> items,
        out string detail)
    {
        detail = string.Empty;
        var depth = 0;
        var quote = '\0';
        var itemStart = from;
        for (var position = from; position < to; position++)
        {
            var current = text[position];
            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (current == '"' || (current == '\'' && (position == from || !char.IsAsciiLetterOrDigit(text[position - 1]))))
            {
                quote = current;
                continue;
            }

            if (current == '(')
            {
                depth++;
            }
            else if (current == ')')
            {
                depth--;
                if (depth < 0)
                {
                    detail = "unbalanced parentheses: a closing parenthesis has no opener.";
                    return false;
                }
            }
            else if (current == separator && depth == 0)
            {
                if (!AddItem(text, itemStart, position, items, out detail))
                {
                    return false;
                }

                itemStart = position + 1;
            }
        }

        if (depth > 0)
        {
            detail = "unbalanced parentheses: a closing parenthesis is missing.";
            return false;
        }

        return AddItem(text, itemStart, to, items, out detail);
    }

    private static bool AddItem(string text, int from, int to, List<string> items, out string detail)
    {
        detail = string.Empty;
        var start = from;
        while (start < to && IsTrivia(text[start]))
        {
            start++;
        }

        var end = to;
        while (end > start && IsTrivia(text[end - 1]))
        {
            end--;
        }

        if (start >= end)
        {
            detail = "an empty operand item carries no value.";
            return false;
        }

        items.Add(text.Substring(start, end - start));
        return true;
    }

    private static bool IsTrivia(char value) => value == ' ' || value == '\t' || value == '\r' || value == '\n';

    private static bool TryClassify(
        ResolvedCpuPack pack,
        string itemText,
        PackStatementParserOptions options,
        out ClassifiedItem? item,
        out Diagnostic? error)
    {
        item = null;
        error = null;

        if (itemText.Length >= 2 && itemText[0] == '(' && itemText[itemText.Length - 1] == ')')
        {
            return TryClassifyIndirect(pack, itemText, options, out item, out error);
        }

        var register = FindRegister(pack, itemText, options.AllowLowerCaseMnemonics);
        if (register is null
            && !options.AllowLowerCaseMnemonics
            && FindRegister(pack, itemText, true) is not null)
        {
            error = IllegalRegister(string.Concat(
                "'", itemText, "' is not a register; lowercase spellings need the K switch."));
            return false;
        }

        var condition = FindCondition(pack, itemText, options.AllowLowerCaseMnemonics);
        if (condition is null
            && !options.AllowLowerCaseMnemonics
            && FindCondition(pack, itemText, true) is not null)
        {
            error = SyntaxError(string.Concat(
                "'", itemText, "' is not a condition code; lowercase spellings need the K switch."));
            return false;
        }

        if (register is not null || condition is not null)
        {
            item = ClassifiedItem.Bare(itemText, register, condition, null, false);
            return true;
        }

        var outcome = TryParseLiteral(itemText, out var literal);
        if (outcome == LiteralOutcome.Value)
        {
            item = ClassifiedItem.Bare(itemText, null, null, literal, false);
            return true;
        }

        if (outcome == LiteralOutcome.Overflow)
        {
            item = ClassifiedItem.Bare(itemText, null, null, null, false);
            return true;
        }

        if (itemText[0] == '$')
        {
            item = ClassifiedItem.Bare(itemText, null, null, null, false);
            return true;
        }

        item = ClassifiedItem.Bare(itemText, null, null, null, IsBareSymbol(itemText));
        return true;
    }

    private static bool TryClassifyIndirect(
        ResolvedCpuPack pack,
        string itemText,
        PackStatementParserOptions options,
        out ClassifiedItem? item,
        out Diagnostic? error)
    {
        item = null;
        error = null;

        var innerStart = 1;
        while (innerStart < itemText.Length - 1 && IsTrivia(itemText[innerStart]))
        {
            innerStart++;
        }

        var innerEnd = itemText.Length - 1;
        while (innerEnd > innerStart && IsTrivia(itemText[innerEnd - 1]))
        {
            innerEnd--;
        }

        if (innerStart >= innerEnd)
        {
            error = SyntaxError("empty parentheses carry no address.");
            return false;
        }

        var inner = itemText.Substring(innerStart, innerEnd - innerStart);
        if (!ContainsParenthesis(inner))
        {
            var innerRegister = FindRegister(pack, inner, options.AllowLowerCaseMnemonics);
            if (innerRegister is not null)
            {
                item = ClassifiedItem.IndirectRegister(itemText, innerRegister);
                return true;
            }

            if (!options.AllowLowerCaseMnemonics && FindRegister(pack, inner, true) is not null)
            {
                error = IllegalRegister(string.Concat(
                    "'", inner, "' is not a register; lowercase spellings need the K switch."));
                return false;
            }

            if (TrySplitIndexBase(inner, out var baseName, out _))
            {
                var baseRegister = FindRegister(pack, baseName, options.AllowLowerCaseMnemonics);
                if (baseRegister is not null && baseRegister.WidthBits == 16)
                {
                    item = ClassifiedItem.IndirectIndexed(itemText, baseRegister);
                    return true;
                }

                if (!options.AllowLowerCaseMnemonics
                    && FindRegister(pack, baseName, true) is { WidthBits: 16 })
                {
                    error = IllegalRegister(string.Concat(
                        "'", baseName, "' is not a register; lowercase spellings need the K switch."));
                    return false;
                }
            }
        }

        item = ClassifiedItem.IndirectAbsolute(itemText);
        return true;
    }

    private static bool ContainsParenthesis(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '(' || text[index] == ')')
            {
                return true;
            }
        }

        return false;
    }

    private static bool TrySplitIndexBase(string inner, out string baseName, out string displacement)
    {
        baseName = string.Empty;
        displacement = string.Empty;

        for (var index = 1; index < inner.Length; index++)
        {
            if (inner[index] != '+' && inner[index] != '-')
            {
                continue;
            }

            var baseStart = 0;
            while (baseStart < index && IsTrivia(inner[baseStart]))
            {
                baseStart++;
            }

            var baseEnd = index;
            while (baseEnd > baseStart && IsTrivia(inner[baseEnd - 1]))
            {
                baseEnd--;
            }

            var dispStart = index + 1;
            while (dispStart < inner.Length && IsTrivia(inner[dispStart]))
            {
                dispStart++;
            }

            var dispEnd = inner.Length;
            while (dispEnd > dispStart && IsTrivia(inner[dispEnd - 1]))
            {
                dispEnd--;
            }

            if (baseEnd > baseStart && dispEnd > dispStart)
            {
                baseName = inner.Substring(baseStart, baseEnd - baseStart);
                displacement = inner.Substring(dispStart, dispEnd - dispStart);
                return true;
            }

            return false;
        }

        return false;
    }

    private static RegisterDefinition? FindRegister(ResolvedCpuPack pack, string name, bool ignoreCase)
    {
        for (var index = 0; index < pack.Registers.Count; index++)
        {
            var candidate = pack.Registers[index];
            if (candidate is null)
            {
                continue;
            }

            if (RegisterNameMatches(candidate, name, ignoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool RegisterNameMatches(RegisterDefinition register, string name, bool ignoreCase)
    {
        if (ignoreCase ? AsciiMnemonic.Equals(register.Name, name) : AsciiMnemonic.EqualsExact(register.Name, name))
        {
            return true;
        }

        for (var alias = 0; alias < register.Aliases.Count; alias++)
        {
            var candidate = register.Aliases[alias];
            if (candidate is not null
                && (ignoreCase ? AsciiMnemonic.Equals(candidate, name) : AsciiMnemonic.EqualsExact(candidate, name)))
            {
                return true;
            }
        }

        return false;
    }

    private static ConditionCodeDefinition? FindCondition(ResolvedCpuPack pack, string name, bool ignoreCase)
    {
        for (var index = 0; index < pack.ConditionCodes.Count; index++)
        {
            var candidate = pack.ConditionCodes[index];
            if (ignoreCase ? AsciiMnemonic.Equals(candidate.Name, name) : AsciiMnemonic.EqualsExact(candidate.Name, name))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsBareSymbol(string text)
    {
        var start = text[0] == '%' ? 1 : 0;
        if (start >= text.Length)
        {
            return false;
        }

        for (var index = start; index < text.Length; index++)
        {
            if (IsOperatorChar(text[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsOperatorChar(char value) =>
        value == ' ' || value == '\t' || value == '\r' || value == '\n'
        || value == '+' || value == '-' || value == '*' || value == '/'
        || value == '&' || value == '|' || value == '^'
        || value == '<' || value == '>' || value == '=' || value == '~'
        || value == '(' || value == ')';

    private static LiteralOutcome TryParseLiteral(string text, out CpuOperandLiteral? literal)
    {
        literal = null;

        if (text.Length == 0)
        {
            return LiteralOutcome.None;
        }

        if (text[0] == '%')
        {
            if (text.Length < 2)
            {
                return LiteralOutcome.None;
            }

            for (var index = 1; index < text.Length; index++)
            {
                if (text[index] != '0' && text[index] != '1')
                {
                    return LiteralOutcome.None;
                }
            }

            if (!TryParseUnsigned(text, 1, text.Length, 2, out var binary))
            {
                return LiteralOutcome.Overflow;
            }

            literal = new CpuOperandLiteral(binary, text, 2, text.Length - 1, true, false);
            return LiteralOutcome.Value;
        }

        if (text[0] == '$')
        {
            if (text.Length < 2)
            {
                return LiteralOutcome.None;
            }

            for (var index = 1; index < text.Length; index++)
            {
                if (!IsHexDigit(text[index]))
                {
                    return LiteralOutcome.None;
                }
            }

            if (!TryParseUnsigned(text, 1, text.Length, 16, out var hexPrefixed))
            {
                return LiteralOutcome.Overflow;
            }

            literal = new CpuOperandLiteral(hexPrefixed, text, 16, text.Length - 1, true, false);
            return LiteralOutcome.Value;
        }

        if (text.Length >= 3 && text[0] == '0' && (text[1] == 'x' || text[1] == 'X'))
        {
            for (var index = 2; index < text.Length; index++)
            {
                if (!IsHexDigit(text[index]))
                {
                    return LiteralOutcome.None;
                }
            }

            if (!TryParseUnsigned(text, 2, text.Length, 16, out var hexC))
            {
                return LiteralOutcome.Overflow;
            }

            literal = new CpuOperandLiteral(hexC, text, 16, text.Length - 2, true, false);
            return LiteralOutcome.Value;
        }

        var last = text[text.Length - 1];
        if (text.Length >= 2 && IsDecimalDigit(text[0]) && (last == 'B' || last == 'b'))
        {
            var allBinary = true;
            for (var index = 0; index < text.Length - 1; index++)
            {
                if (text[index] != '0' && text[index] != '1')
                {
                    allBinary = false;
                    break;
                }
            }

            if (allBinary)
            {
                if (!TryParseUnsigned(text, 0, text.Length - 1, 2, out var binSuffixed))
                {
                    return LiteralOutcome.Overflow;
                }

                literal = new CpuOperandLiteral(binSuffixed, text, 2, text.Length - 1, false, true);
                return LiteralOutcome.Value;
            }
        }

        if (text.Length >= 2 && IsDecimalDigit(text[0]) && (last == 'H' || last == 'h'))
        {
            for (var index = 0; index < text.Length - 1; index++)
            {
                if (!IsHexDigit(text[index]))
                {
                    return LiteralOutcome.None;
                }
            }

            if (!TryParseUnsigned(text, 0, text.Length - 1, 16, out var hexSuffixed))
            {
                return LiteralOutcome.Overflow;
            }

            literal = new CpuOperandLiteral(hexSuffixed, text, 16, text.Length - 1, false, true);
            return LiteralOutcome.Value;
        }

        for (var index = 0; index < text.Length; index++)
        {
            if (!IsDecimalDigit(text[index]))
            {
                return LiteralOutcome.None;
            }
        }

        if (!TryParseUnsigned(text, 0, text.Length, 10, out var plain))
        {
            return LiteralOutcome.Overflow;
        }

        literal = new CpuOperandLiteral(plain, text, 10, text.Length, false, false);
        return LiteralOutcome.Value;
    }

    private static bool TryParseUnsigned(string text, int from, int to, int radix, out uint value)
    {
        value = 0;
        ulong accumulator = 0;
        for (var index = from; index < to; index++)
        {
            accumulator = (accumulator * (uint)radix) + (uint)HexValue(text[index]);
            if (accumulator > uint.MaxValue)
            {
                value = 0;
                return false;
            }
        }

        value = (uint)accumulator;
        return true;
    }

    private static bool IsDecimalDigit(char value) => value >= '0' && value <= '9';

    private static bool IsHexDigit(char value) =>
        (value >= '0' && value <= '9')
        || (value >= 'A' && value <= 'F')
        || (value >= 'a' && value <= 'f');

    private static int HexValue(char value)
    {
        if (value >= '0' && value <= '9')
        {
            return value - '0';
        }

        if (value >= 'A' && value <= 'F')
        {
            return value - 'A' + 10;
        }

        return value - 'a' + 10;
    }

    private static bool PositionCompatible(
        OperandPattern pattern,
        AddressingModeDefinition mode,
        ClassifiedItem item)
    {
        switch (mode.Notation)
        {
            case OperandNotationKind.Register:
                return item.Shape == ItemShape.Bare
                    && item.Register is not null
                    && (mode.ValueKind == CpuOperandValueKind.Register || mode.ValueKind == CpuOperandValueKind.None)
                    && item.Register.WidthBits == pattern.WidthBits
                    && pattern.FixedCondition is null
                    && (pattern.FixedRegister is null || FixedMatches(pattern.FixedRegister, item.Register));
            case OperandNotationKind.Condition:
                return item.Shape == ItemShape.Bare
                    && item.Condition is not null
                    && (mode.ValueKind == CpuOperandValueKind.Condition || mode.ValueKind == CpuOperandValueKind.None)
                    && pattern.FixedRegister is null
                    && (pattern.FixedCondition is null || AsciiMnemonic.Equals(item.Condition.Value.Name, pattern.FixedCondition));
            case OperandNotationKind.Immediate:
                return item.Shape == ItemShape.Bare
                    && item.Register is null
                    && item.Condition is null
                    && (mode.ValueKind == CpuOperandValueKind.Integer
                        || mode.ValueKind == CpuOperandValueKind.Address
                        || mode.ValueKind == CpuOperandValueKind.None)
                    && pattern.FixedRegister is null
                    && pattern.FixedCondition is null
                    && (!pattern.FixedValue.HasValue
                        || (item.Literal is not null && item.Literal.Value == pattern.FixedValue.Value));
            case OperandNotationKind.IndirectRegister:
                return item.Shape == ItemShape.IndirectRegister
                    && (mode.ValueKind == CpuOperandValueKind.Address || mode.ValueKind == CpuOperandValueKind.None)
                    && pattern.FixedCondition is null
                    && (pattern.FixedRegister is null
                        || (item.InnerRegister is not null && FixedMatches(pattern.FixedRegister, item.InnerRegister)));
            case OperandNotationKind.IndirectIndexed:
                return item.Shape == ItemShape.IndirectIndexed
                    && (mode.ValueKind == CpuOperandValueKind.Address || mode.ValueKind == CpuOperandValueKind.None)
                    && pattern.FixedCondition is null
                    && (pattern.FixedRegister is null
                        || (item.IndexBase is not null && FixedMatches(pattern.FixedRegister, item.IndexBase)));
            case OperandNotationKind.IndirectAbsolute:
                return item.Shape == ItemShape.IndirectAbsolute
                    && (mode.ValueKind == CpuOperandValueKind.Address || mode.ValueKind == CpuOperandValueKind.None)
                    && pattern.FixedRegister is null
                    && pattern.FixedCondition is null;
            default:
                return false;
        }
    }

    private static bool FixedMatches(string fixedRegister, RegisterDefinition register)
    {
        // Pack-internal consistency (the loader validated the fixed name the
        // same way), so the K switch does not apply here: always match the
        // canonical name and aliases ASCII-insensitively.
        if (AsciiMnemonic.Equals(register.Name, fixedRegister))
        {
            return true;
        }

        for (var alias = 0; alias < register.Aliases.Count; alias++)
        {
            if (register.Aliases[alias] is not null && AsciiMnemonic.Equals(register.Aliases[alias], fixedRegister))
            {
                return true;
            }
        }

        return false;
    }

    private static CpuOperand BuildOperand(ClassifiedItem item, AddressingModeDefinition mode) =>
        mode.Notation switch
        {
            OperandNotationKind.Register => CpuOperand.Register(item.Register!.Name),
            OperandNotationKind.Condition => CpuOperand.Condition(item.Condition!.Value.Name),
            OperandNotationKind.Immediate => item.Literal is not null
                ? CpuOperand.LiteralOf(item.Literal)
                : item.IsSymbol ? CpuOperand.Symbol(item.Text) : CpuOperand.Expression(item.Text),
            _ => CpuOperand.Expression(item.Text),
        };

    private static bool IsAllNul(string text, int start, int end)
    {
        for (var index = start; index < end; index++)
        {
            if (text[index] != '\0')
            {
                return false;
            }
        }

        return start < end;
    }

    private static Diagnostic Mismatch(ResolvedCpuPack pack, List<int> candidates, List<ClassifiedItem> items)
    {
        var head = pack.Instructions[candidates[0]]!.Mnemonic;

        var sameArity = new List<int>();
        for (var candidate = 0; candidate < candidates.Count; candidate++)
        {
            if (pack.Instructions[candidates[candidate]]!.Operands.Count == items.Count)
            {
                sameArity.Add(candidates[candidate]);
            }
        }

        if (sameArity.Count == 0)
        {
            var arities = new List<int>();
            for (var candidate = 0; candidate < candidates.Count; candidate++)
            {
                var arity = pack.Instructions[candidates[candidate]]!.Operands.Count;
                if (!arities.Contains(arity))
                {
                    arities.Add(arity);
                }
            }

            return SyntaxError(string.Concat(
                "mnemonic '", head, "' takes ", JoinArities(arities), " ",
                arities.Count == 1 && arities[0] == 1 ? "operand" : "operands",
                " but ", items.Count.ToString(CultureInfo.InvariantCulture), " ",
                items.Count == 1 ? "was" : "were", " given."));
        }

        var illegalRegisterIndex = -1;
        for (var candidate = 0; candidate < sameArity.Count; candidate++)
        {
            var definition = pack.Instructions[sameArity[candidate]]!;
            var allRegisterCaused = true;
            var firstBad = -1;
            for (var position = 0; position < items.Count; position++)
            {
                AddressingModeDefinition? mode = null;
                var matches = pack.TryFindAddressingMode(definition.Operands[position].ModeName, out var found)
                    && (mode = found) is not null
                    && PositionCompatible(definition.Operands[position], mode, items[position]);
                if (matches)
                {
                    continue;
                }

                if (firstBad < 0)
                {
                    firstBad = position;
                }

                // Only treat a bare identifier (symbol) at a register position as an
                // illegal register name; numeric/character literals and compound
                // expressions indicate a missing immediate/expression pattern instead.
                if (mode is null
                    || mode.Notation != OperandNotationKind.Register
                    || items[position].Shape != ItemShape.Bare
                    || items[position].Register is not null
                    || !items[position].IsSymbol)
                {
                    allRegisterCaused = false;
                    break;
                }
            }

            if (firstBad >= 0 && allRegisterCaused)
            {
                illegalRegisterIndex = firstBad;
                break;
            }
        }

        if (illegalRegisterIndex >= 0)
        {
            return IllegalRegister(string.Concat("'", items[illegalRegisterIndex].Text, "' is not a register."));
        }

        return SyntaxError(string.Concat(
            "no operand pattern of '", head, "' matches ",
            items.Count.ToString(CultureInfo.InvariantCulture), " ",
            items.Count == 1 ? "operand" : "operands", "."));
    }

    private static string JoinArities(List<int> arities)
    {
        var text = string.Empty;
        for (var index = 0; index < arities.Count; index++)
        {
            if (index > 0)
            {
                text = string.Concat(text, " or ");
            }

            text = string.Concat(text, arities[index].ToString(CultureInfo.InvariantCulture));
        }

        return text;
    }

    private static int OccurrenceOf(ResolvedCpuPack pack, int slot)
    {
        // The same insensitive-occurrence counting ResolvedCpuPack and the
        // loader use, so the reference always resolves back to this slot even
        // for pathological case-duplicate packs the loader does not forbid.
        var mnemonic = pack.Instructions[slot]!.Mnemonic;
        var occurrence = 0;
        for (var index = 0; index < slot; index++)
        {
            var earlier = pack.Instructions[index];
            if (earlier is not null && AsciiMnemonic.Equals(earlier.Mnemonic, mnemonic))
            {
                occurrence++;
            }
        }

        return occurrence;
    }

    private static PackStatementParseResult Fail(Diagnostic diagnostic) =>
        new(null, new[] { diagnostic });

    private static Diagnostic SyntaxError(string detail) =>
        new(Code(SyntaxErrorCode), null, string.Concat(SyntaxErrorMessage, ": ", detail));

    private static Diagnostic IllegalRegister(string detail) =>
        new(Code(IllegalRegisterCode), null, string.Concat(IllegalRegisterMessage, ": ", detail));

    private static DiagnosticCode Code(string value)
    {
        if (!DiagnosticCode.TryCreate(value, out var code))
        {
            throw new InvalidOperationException(string.Concat("The diagnostic code '", value, "' is malformed."));
        }

        return code;
    }

    private enum MatchOutcome
    {
        None = 0,
        Matched = 1,
        Ambiguous = 2,
    }

    private enum ItemShape
    {
        Bare = 0,
        IndirectRegister = 1,
        IndirectIndexed = 2,
        IndirectAbsolute = 3,
    }

    private enum LiteralOutcome
    {
        None = 0,
        Value = 1,
        Overflow = 2,
    }

    private sealed class ClassifiedItem
    {
        private ClassifiedItem(
            string text,
            ItemShape shape,
            RegisterDefinition? register,
            ConditionCodeDefinition? condition,
            CpuOperandLiteral? literal,
            bool isSymbol,
            RegisterDefinition? innerRegister,
            RegisterDefinition? indexBase)
        {
            Text = text;
            Shape = shape;
            Register = register;
            Condition = condition;
            Literal = literal;
            IsSymbol = isSymbol;
            InnerRegister = innerRegister;
            IndexBase = indexBase;
        }

        public string Text { get; }

        public ItemShape Shape { get; }

        public RegisterDefinition? Register { get; }

        public ConditionCodeDefinition? Condition { get; }

        public CpuOperandLiteral? Literal { get; }

        public bool IsSymbol { get; }

        public RegisterDefinition? InnerRegister { get; }

        public RegisterDefinition? IndexBase { get; }

        public static ClassifiedItem Bare(
            string text,
            RegisterDefinition? register,
            ConditionCodeDefinition? condition,
            CpuOperandLiteral? literal,
            bool isSymbol) =>
            new(text, ItemShape.Bare, register, condition, literal, isSymbol, null, null);

        public static ClassifiedItem IndirectRegister(string text, RegisterDefinition inner) =>
            new(text, ItemShape.IndirectRegister, null, null, null, false, inner, null);

        public static ClassifiedItem IndirectIndexed(string text, RegisterDefinition indexBase) =>
            new(text, ItemShape.IndirectIndexed, null, null, null, false, null, indexBase);

        public static ClassifiedItem IndirectAbsolute(string text) =>
            new(text, ItemShape.IndirectAbsolute, null, null, null, false, null, null);
    }
}
