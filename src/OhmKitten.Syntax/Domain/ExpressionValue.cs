using OhmKitten.Common.Domain;

namespace OhmKitten.Syntax.Domain;

public enum ExpressionValueStatus
{
    None,
    Resolved,
    Unresolved,
    Error
}

/// <summary>
/// The outcome of evaluating one expression node: a determined value, an
/// undetermined forward reference, or an error. An undetermined value never
/// substitutes a placeholder such as zero; reading <see cref="Value"/> unless
/// <see cref="Status"/> is <see cref="ExpressionValueStatus.Resolved"/> throws.
/// </summary>
public readonly struct ExpressionValue : IEquatable<ExpressionValue>
{
    private readonly uint _value;
    private readonly Error _error;

    private ExpressionValue(ExpressionValueStatus status, uint value, Error error)
    {
        Status = status;
        _value = value;
        _error = error;
    }

    public ExpressionValueStatus Status { get; }

    /// <summary>Gets the determined value; only valid for resolved values.</summary>
    public uint Value => Status == ExpressionValueStatus.Resolved
        ? _value
        : throw new InvalidOperationException("An unresolved or failed expression value has no value.");

    /// <summary>Gets the evaluation failure; only valid for error values.</summary>
    public Error Error => Status == ExpressionValueStatus.Error
        ? _error
        : throw new InvalidOperationException("Only a failed expression value has an error.");

    /// <summary>Returns false for the default struct value, which carries no outcome.</summary>
    public bool IsValid => Status != ExpressionValueStatus.None;

    public bool IsResolved => Status == ExpressionValueStatus.Resolved;

    public bool IsUnresolved => Status == ExpressionValueStatus.Unresolved;

    public bool IsError => Status == ExpressionValueStatus.Error;

    public static ExpressionValue Resolved(uint value) =>
        new(ExpressionValueStatus.Resolved, value, default);

    public static ExpressionValue Unresolved() =>
        new(ExpressionValueStatus.Unresolved, 0, default);

    public static ExpressionValue Failure(Error error)
    {
        if (!error.IsValid)
        {
            throw new ArgumentException("A failure value requires a valid error.", nameof(error));
        }

        return new ExpressionValue(ExpressionValueStatus.Error, 0, error);
    }

    public bool Equals(ExpressionValue other) =>
        Status == other.Status
        && _value == other._value
        && _error.Equals(other._error);

    public override bool Equals(object? obj) => obj is ExpressionValue other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Status, _value, _error);

    public static bool operator ==(ExpressionValue left, ExpressionValue right) => left.Equals(right);

    public static bool operator !=(ExpressionValue left, ExpressionValue right) => !left.Equals(right);
}
