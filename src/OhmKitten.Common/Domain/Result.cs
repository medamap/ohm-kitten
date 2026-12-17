namespace OhmKitten.Common.Domain;

/// <summary>Represents the success or failure of an operation with no result value.</summary>
public sealed class Result
{
    private readonly Error? _error;

    private Result(Error? error)
    {
        _error = error;
    }

    public bool IsSuccess => !_error.HasValue;

    public bool IsFailure => _error.HasValue;

    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => new(null);

    public static Result Failure(Error error)
    {
        if (!error.IsValid)
        {
            throw new ArgumentException("A failure result requires a valid error.", nameof(error));
        }

        return new Result(error);
    }
}
