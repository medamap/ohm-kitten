using OhmKitten.Syntax.Domain;
using Xunit;

namespace OhmKitten.Syntax.Tests;

public sealed class StructuredMnemonicTests
{
    [Theory]
    [InlineData("IF", StructuredHead.If)]
    [InlineData("WHILE", StructuredHead.While)]
    [InlineData("UNTIL", StructuredHead.Until)]
    [InlineData("DO", StructuredHead.Do)]
    [InlineData("EXIT", StructuredHead.Exit)]
    [InlineData("EF", StructuredHead.ElseIf)]
    [InlineData("ELSEIF", StructuredHead.ElseIf)]
    [InlineData("ELSE", StructuredHead.Else)]
    [InlineData("FI", StructuredHead.EndIf)]
    [InlineData("ENDIF", StructuredHead.EndIf)]
    [InlineData("{", StructuredHead.OpenBrace)]
    [InlineData("}", StructuredHead.CloseBrace)]
    [InlineData("[", StructuredHead.OpenBrace)]
    [InlineData("]", StructuredHead.CloseBrace)]
    [InlineData("if", StructuredHead.If)]
    [InlineData("While", StructuredHead.While)]
    [InlineData("until", StructuredHead.Until)]
    [InlineData("do", StructuredHead.Do)]
    [InlineData("exit", StructuredHead.Exit)]
    [InlineData("ef", StructuredHead.ElseIf)]
    [InlineData("elseif", StructuredHead.ElseIf)]
    [InlineData("else", StructuredHead.Else)]
    [InlineData("fi", StructuredHead.EndIf)]
    [InlineData("endif", StructuredHead.EndIf)]
    public void HandledHeadsMatchTheirKinds(string head, StructuredHead expected)
    {
        Assert.True(StructuredMnemonic.TryParseHead(head, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("LD")]
    [InlineData("DB")]
    [InlineData("IFX")]
    [InlineData("XIF")]
    [InlineData("WHIL")]
    [InlineData("EXITM")]
    [InlineData("THEN")]
    [InlineData("AND")]
    [InlineData("$IF")]
    [InlineData("{{")]
    [InlineData("}}")]
    [InlineData("{X")]
    [InlineData("[[")]
    [InlineData("]]")]
    [InlineData("[NAME]")]
    [InlineData("[HL]")]
    public void OtherHeadsAreLeftForLaterStages(string? head)
    {
        Assert.False(StructuredMnemonic.TryParseHead(head, out _));
    }

    [Theory]
    [InlineData(StructuredHead.If, "IF")]
    [InlineData(StructuredHead.While, "WHILE")]
    [InlineData(StructuredHead.Until, "UNTIL")]
    [InlineData(StructuredHead.Do, "DO")]
    [InlineData(StructuredHead.Exit, "EXIT")]
    [InlineData(StructuredHead.ElseIf, "EF")]
    [InlineData(StructuredHead.Else, "ELSE")]
    [InlineData(StructuredHead.EndIf, "FI")]
    [InlineData(StructuredHead.OpenBrace, "{")]
    [InlineData(StructuredHead.CloseBrace, "}")]
    public void CanonicalNamesCoverEveryHead(StructuredHead head, string expected)
    {
        Assert.Equal(expected, StructuredMnemonic.CanonicalName(head));
    }

    [Fact]
    public void CanonicalNameRejectsUnknownHeads()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StructuredMnemonic.CanonicalName((StructuredHead)99));
    }
}
