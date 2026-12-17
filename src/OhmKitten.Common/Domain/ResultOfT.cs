namespace OhmKitten.Common.Domain;

/// <summary>Represents either a value or a structured failure without exception-based control flow.</summary>
public sealed class Result<T>
{
    private readonly T? _value;
    private readonly Error? _error;

    private Result(T? value, Error? error)
    {
        _value = value;
        _error = error;
    }

    public bool IsSuccess => !_error.HasValue;

    public bool IsFailure => _error.HasValue;

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(Error error)
    {
        if (!error.IsValid)
        {
            throw new ArgumentException("A failure result requires a valid error.", nameof(error));
        }

        return new Result<T>(default, error);
    }
}
