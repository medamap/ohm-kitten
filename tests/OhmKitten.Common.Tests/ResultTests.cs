using OhmKitten.Common.Domain;
using Xunit;

namespace OhmKitten.Common.Tests;

public sealed class ResultTests
{
    [Fact]
    public void GenericSuccessExposesValueAndNoError()
    {
        var result = Result<int>.Success(42);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(42, result.Value);
        Assert.Throws<InvalidOperationException>(() => _ = result.Error);
    }

    [Fact]
    public void GenericFailureExposesErrorAndNoValue()
    {
        var error = new Error("bad_input", "Input is invalid.");
        var result = Result<int>.Failure(error);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }

    [Fact]
    public void GenericSuccessCanRepresentANullReferenceValue()
    {
        var result = Result<string?>.Success(null);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public void FailureFactoriesRejectAnInvalidDefaultError()
    {
        Assert.Throws<ArgumentException>(() => Result<int>.Failure(default));
        Assert.Throws<ArgumentException>(() => Result.Failure(default));
    }

    [Fact]
    public void NonGenericResultRepresentsSuccessAndFailure()
    {
        var success = Result.Success();
        var error = new Error("write_failed", "Output could not be written.");
        var failure = Result.Failure(error);

        Assert.True(success.IsSuccess);
        Assert.False(success.IsFailure);
        Assert.Throws<InvalidOperationException>(() => _ = success.Error);
        Assert.False(failure.IsSuccess);
        Assert.True(failure.IsFailure);
        Assert.Equal(error, failure.Error);
    }
}
