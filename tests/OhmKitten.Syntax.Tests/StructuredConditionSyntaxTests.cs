using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredConditionSyntaxTests
{
    [Fact]
    public void NullOperandIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            StructuredConditionSyntax.TryParseCondition(null!, true, out _, out _, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \t")]
    public void EmptyConditionReportsEmpty(string text)
    {
        Assert.False(StructuredConditionSyntax.TryParseCondition(
            text,
            true,
            out var condition,
            out var error,
            out var detail));

        Assert.Null(condition);
        Assert.Equal(StructuredConditionError.Empty, error);
        Assert.Equal("a condition is required.", detail);
    }

    [Theory]
    [InlineData("C")]
    [InlineData("  HL  ")]
    [InlineData("COUNT")]
    public void BareNameBecomesASymbolReference(string text)
    {
        Assert.True(TryParse(text, out var condition));

        Assert.Equal(ExpressionNodeKind.SymbolReference, condition!.Kind);
        Assert.Equal(text.Trim(), condition.Name);
    }

    [Theory]
    [InlineData("0", 0u)]
    [InlineData("255", 255u)]
    [InlineData("4294967295", 4294967295u)]
    public void BareDecimalBecomesALiteralWithItsSpelling(string text, uint expected)
    {
        Assert.True(TryParse(text, out var condition));

        Assert.Equal(ExpressionNodeKind.NumericLiteral, condition!.Kind);
        var literal = condition.Literal!.Value;
        Assert.Equal(expected, literal.Value);
        Assert.Equal(text, literal.OriginalText);
    }

    [Fact]
    public void BareDollarBecomesTheCurrentLocation()
    {
        Assert.True(TryParse("$", out var condition));

        Assert.Equal(ExpressionNodeKind.CurrentLocation, condition!.Kind);
    }

    [Theory]
    [InlineData("A=8", "=", "A", "8")]
    [InlineData("C<>7", "<>", "C", "7")]
    [InlineData("A<8", "<", "A", "8")]
    [InlineData("A>8", ">", "A", "8")]
    [InlineData("A<=8", "<=", "A", "8")]
    [InlineData("A>=8", ">=", "A", "8")]
    [InlineData("HL = COUNT", "=", "HL", "COUNT")]
    public void ComparisonsBecomeBinaryOperations(string text, string token, string left, string right)
    {
        Assert.True(TryParse(text, out var condition));

        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal(token, condition.OperatorToken);
        Assert.Equal(ExpressionNodeKind.SymbolReference, condition.Left!.Kind);
        Assert.Equal(left, condition.Left.Name);
        if (condition.Right!.Kind == ExpressionNodeKind.SymbolReference)
        {
            Assert.Equal(right, condition.Right.Name);
        }
        else
        {
            Assert.Equal(ExpressionNodeKind.NumericLiteral, condition.Right.Kind);
            Assert.Equal(right, condition.Right.Literal!.Value.OriginalText);
        }
    }

    [Fact]
    public void AndJoinsTwoComparisons()
    {
        Assert.True(TryParse("A=1 AND B=2", out var condition));

        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal("AND", condition.OperatorToken);
        Assert.Equal("=", condition.Left!.OperatorToken);
        Assert.Equal("=", condition.Right!.OperatorToken);
    }

    [Fact]
    public void OrJoinsTwoComparisons()
    {
        Assert.True(TryParse("A=1 OR B=2", out var condition));

        Assert.Equal("OR", condition!.OperatorToken);
        Assert.Equal("=", condition.Left!.OperatorToken);
        Assert.Equal("=", condition.Right!.OperatorToken);
    }

    [Fact]
    public void AndBindsTighterThanOr()
    {
        Assert.True(TryParse("A=1 OR B=2 AND C=3", out var condition));

        Assert.Equal("OR", condition!.OperatorToken);
        Assert.Equal("=", condition.Left!.OperatorToken);
        Assert.Equal("AND", condition.Right!.OperatorToken);
    }

    [Fact]
    public void LogicalOperatorsAssociateToTheLeft()
    {
        Assert.True(TryParse("A=1 AND B=2 AND C=3", out var condition));

        Assert.Equal("AND", condition!.OperatorToken);
        Assert.Equal("AND", condition.Left!.OperatorToken);
        Assert.Equal("=", condition.Right!.OperatorToken);
    }

    [Fact]
    public void LogicalWordsIgnoreAsciiCase()
    {
        Assert.True(TryParse("a=1 and b=2 or c=3", out var condition));

        Assert.Equal("OR", condition!.OperatorToken);
        Assert.Equal("AND", condition.Left!.OperatorToken);
    }

    [Theory]
    [InlineData("A=1 AND B=2", "AND")]
    [InlineData("A=1 or B=2", "or")]
    public void DisallowedLogicalOperatorsReportIllegalLogical(string text, string word)
    {
        Assert.False(StructuredConditionSyntax.TryParseCondition(
            text,
            false,
            out var condition,
            out var error,
            out var detail));

        Assert.Null(condition);
        Assert.Equal(StructuredConditionError.IllegalLogical, error);
        Assert.Equal(string.Concat("'", word, "' is not allowed in this condition."), detail);
    }

    [Theory]
    [InlineData("CANDY=1", "CANDY")]
    [InlineData("ORBIT<>0", "ORBIT")]
    [InlineData("AN=1", "AN")]
    public void LogicalPrefixesInsideNamesAreNotOperators(string text, string name)
    {
        Assert.True(TryParse(text, out var condition));

        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal(name, condition.Left!.Name);
    }

    [Fact]
    public void TrailingWordWithoutBoundaryIsMalformed()
    {
        Assert.False(TryParse("A ANDB=1", out _, out var error, out _));

        Assert.Equal(StructuredConditionError.Malformed, error);
    }

    [Theory]
    [InlineData("A=", "a comparison needs two terms.")]
    [InlineData("=1", "a comparison needs two terms.")]
    [InlineData("A B", "'B' is not a comparison.")]
    [InlineData("A=1 B=2", "unexpected text follows the condition.")]
    [InlineData("A=4294967296", "the number '4294967296' is out of range.")]
    [InlineData("A=1 AND", "'AND' needs a condition on its right.")]
    [InlineData("A=1 OR", "'OR' needs a condition on its right.")]
    public void MalformedConditionsReportMalformedWithDetails(string text, string detail)
    {
        Assert.False(StructuredConditionSyntax.TryParseCondition(
            text,
            true,
            out var condition,
            out var error,
            out var actual));

        Assert.Null(condition);
        Assert.Equal(StructuredConditionError.Malformed, error);
        Assert.Equal(detail, actual);
    }

    [Theory]
    [InlineData("A=\"7\"", 0x37u, "\"7\"")]
    [InlineData("A='7'", 0x37u, "'7'")]
    [InlineData("A=\"A\"", 0x41u, "\"A\"")]
    [InlineData("A=\"-\"", 0x2Du, "\"-\"")]
    public void CharacterLiteralsInConditionsPreserveSpellingAndAsciiValue(string text, uint expected, string raw)
    {
        Assert.True(TryParse(text, out var condition));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal("=", condition.OperatorToken);
        Assert.Equal(ExpressionNodeKind.NumericLiteral, condition.Right!.Kind);
        Assert.Equal(expected, condition.Right.Literal!.Value.Value);
        Assert.Equal(raw, condition.Right.Literal.Value.OriginalText);
    }

    [Theory]
    [InlineData("A=\"AB\"")]
    [InlineData("A='12'")]
    [InlineData("A=\"\"")]
    public void MultiCharacterOrEmptyLiteralsInConditionsAreRejected(string text)
    {
        Assert.False(TryParse(text, out var condition, out var error, out _));
        Assert.Null(condition);
        Assert.Equal(StructuredConditionError.Malformed, error);
    }

    [Fact]
    public void UnarySignsHexAndCompoundExpressionsAreAcceptedInConditions()
    {
        Assert.True(TryParse("A=-128", out var neg));
        Assert.Equal(ExpressionNodeKind.UnaryOperation, neg!.Right!.Kind);
        Assert.Equal("-", neg.Right.OperatorToken);
        Assert.Equal(128u, neg.Right.Operand!.Literal!.Value.Value);

        Assert.True(TryParse("A=-MSP", out var negSym));
        Assert.Equal(ExpressionNodeKind.UnaryOperation, negSym!.Right!.Kind);
        Assert.Equal("MSP", negSym.Right.Operand!.Name);

        Assert.True(TryParse("A=+MSP/2", out var posDiv));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, posDiv!.Right!.Kind);
        Assert.Equal("/", posDiv.Right.OperatorToken);

        Assert.True(TryParse("H<080H", out var hex));
        Assert.Equal(ExpressionNodeKind.NumericLiteral, hex!.Right!.Kind);
        Assert.Equal(0x80u, hex.Right.Literal!.Value.Value);
        Assert.Equal("080H", hex.Right.Literal.Value.OriginalText);

        Assert.True(TryParse("00H", out var hexZero));
        Assert.Equal(ExpressionNodeKind.NumericLiteral, hexZero!.Kind);
        Assert.Equal(0u, hexZero.Literal!.Value.Value);
        Assert.Equal("00H", hexZero.Literal.Value.OriginalText);

        Assert.True(TryParse("HL>8191*2", out var mul));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, mul!.Right!.Kind);
        Assert.Equal("*", mul.Right.OperatorToken);

        Assert.True(TryParse("A + 1", out var add));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, add!.Kind);
        Assert.Equal("+", add.OperatorToken);
    }

    [Theory]
    [InlineData("(DE)=\"-\"", "DE")]
    [InlineData("(BC)=0", "BC")]
    [InlineData("(KEY)=27", "KEY")]
    public void MemoryReferenceSyntaxIsAcceptedInConditions(string text, string innerName)
    {
        Assert.True(TryParse(text, out var condition));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal(ExpressionNodeKind.MemoryReference, condition.Left!.Kind);
        Assert.Equal(ExpressionNodeKind.SymbolReference, condition.Left.Operand!.Kind);
        Assert.Equal(innerName, condition.Left.Operand.Name);
    }

    [Fact]
    public void NumericAddressMemoryReferenceAndParenthesizedArithmeticAreDistinguished()
    {
        Assert.True(TryParse("(1000H)=0", out var mem));
        Assert.Equal(ExpressionNodeKind.MemoryReference, mem!.Left!.Kind);
        Assert.Equal(0x1000u, mem.Left.Operand!.Literal!.Value.Value);

        Assert.True(TryParse("(1+2)*3=9", out var arith));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, arith!.Left!.Kind);
        Assert.Equal("*", arith.Left.OperatorToken);
    }

    [Fact]
    public void BitTestAndHistoricalCompoundConditionAreAccepted()
    {
        Assert.True(TryParse("A=\"7\" OR A=\"4\" OR A=\"1\" OR BIT(2,B)=0", out var condition));
        Assert.Equal("OR", condition!.OperatorToken);
        var bitCmp = condition.Right!;
        Assert.Equal("=", bitCmp.OperatorToken);
        Assert.Equal(ExpressionNodeKind.BitTest, bitCmp.Left!.Kind);
        Assert.Equal(2u, bitCmp.Left.Left!.Literal!.Value.Value);
        Assert.Equal("B", bitCmp.Left.Right!.Name);

        Assert.True(TryParse("BIT(7,(HL))=1", out var bitMem));
        Assert.Equal(ExpressionNodeKind.BitTest, bitMem!.Left!.Kind);
        Assert.Equal(ExpressionNodeKind.MemoryReference, bitMem.Left.Right!.Kind);
    }

    [Fact]
    public void DollarNoAndYSwitchOptionsWorkInStructuredConditions()
    {
        Assert.True(TryParse("$NO>100", out var lineCmp));
        Assert.Equal(ExpressionNodeKind.LineNumber, lineCmp!.Left!.Kind);

        Assert.True(StructuredConditionSyntax.TryParseCondition(
            "A=1+2*3",
            true,
            new ExpressionParserOptions(multiplicativePrecedence: true, allowPercentLeadingSymbols: false),
            out var yOn,
            out _,
            out _));
        Assert.Equal("+", yOn!.Right!.OperatorToken);
        Assert.Equal("*", yOn.Right.Right!.OperatorToken);

        Assert.True(StructuredConditionSyntax.TryParseCondition(
            "A=1+2*3",
            true,
            new ExpressionParserOptions(multiplicativePrecedence: false, allowPercentLeadingSymbols: false),
            out var yOff,
            out _,
            out _));
        Assert.Equal("*", yOff!.Right!.OperatorToken);
        Assert.Equal("+", yOff.Right.Left!.OperatorToken);
    }

    [Theory]
    [InlineData("A=<10", "=<")]
    [InlineData("HL=>100", "=>")]
    public void AlternateComparisonOperatorSpellingsAreAccepted(string text, string expectedOp)
    {
        Assert.True(TryParse(text, out var condition));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal(expectedOp, condition.OperatorToken);
    }

    [Theory]
    [InlineData("DEC(E)<>0", "DEC", "E")]
    [InlineData("INC(H)<D", "INC", "H")]
    [InlineData("DEC(IX)=0", "DEC", "IX")]
    [InlineData("INC(DE)>4", "INC", "DE")]
    public void PreDecrementAndPreIncrementTermsAreAccepted(string text, string expectedMod, string expectedTarget)
    {
        Assert.True(TryParse(text, out var condition));
        Assert.Equal(ExpressionNodeKind.BinaryOperation, condition!.Kind);
        Assert.Equal(ExpressionNodeKind.UnaryOperation, condition.Left!.Kind);
        Assert.Equal(expectedMod, condition.Left.OperatorToken);
        Assert.Equal(ExpressionNodeKind.SymbolReference, condition.Left.Operand!.Kind);
        Assert.Equal(expectedTarget, condition.Left.Operand.Name);
    }

    private static bool TryParse(string text, out ExpressionNode? condition) =>
        StructuredConditionSyntax.TryParseCondition(text, true, out condition, out _, out _);

    private static bool TryParse(
        string text,
        out ExpressionNode? condition,
        out StructuredConditionError error,
        out string detail) =>
        StructuredConditionSyntax.TryParseCondition(text, true, out condition, out error, out detail);
}
