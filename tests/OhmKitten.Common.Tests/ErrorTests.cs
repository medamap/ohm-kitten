using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class ErrorTests
{
    [Fact]
    public void ErrorRetainsCodeAndMessageAndHasValueEquality()
    {
        var error = new Error("invalid_source", "Source is invalid.");
        var equal = new Error("invalid_source", "Source is invalid.");
        var other = new Error("invalid_source", "Different message.");

        Assert.True(error.IsValid);
        Assert.Equal("invalid_source", error.Code);
        Assert.Equal("Source is invalid.", error.Message);
        Assert.Equal(error, equal);
        Assert.True(error == equal);
        Assert.True(error != other);
    }

    [Theory]
    [InlineData("", "message")]
    [InlineData("code", " ")]
    public void ErrorRejectsEmptyCodeOrMessage(string code, string message)
    {
        Assert.Throws<ArgumentException>(() => new Error(code, message));
    }

    [Fact]
    public void DefaultErrorIsDetectablyInvalid()
    {
        Assert.False(default(Error).IsValid);
    }
}
