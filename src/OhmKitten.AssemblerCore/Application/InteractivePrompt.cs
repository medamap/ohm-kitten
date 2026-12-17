using OhmKitten.Common.Domain;

namespace OhmKitten.AssemblerCore.Application;

/// <summary>One interactive query emitted by the session through the Q6 interactive port.</summary>
public sealed class InteractivePrompt : IEquatable<InteractivePrompt>
{
    public InteractivePrompt(
        InteractivePromptKind kind,
        string message,
        bool defaultAnswer,
        SourceLocation? location = null)
    {
        if (!Enum.IsDefined(typeof(InteractivePromptKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown interactive prompt kind.");
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("An interactive prompt message must not be empty.", nameof(message));
        }

        if (location.HasValue && !location.Value.IsValid)
        {
            throw new ArgumentException("A source location must be valid when supplied.", nameof(location));
        }

        Kind = kind;
        Message = message;
        DefaultAnswer = defaultAnswer;
        Location = location;
    }

    public InteractivePromptKind Kind { get; }

    public string Message { get; }

    /// <summary>Fallback answer used when no handler responds and the policy selects default answers.</summary>
    public bool DefaultAnswer { get; }

    public SourceLocation? Location { get; }

    /// <summary>Creates a B-switch batch-stop prompt (default answer: false = do not stop).</summary>
    public static InteractivePrompt ForBatchErrorStop(string message, SourceLocation? location = null) =>
        new(InteractivePromptKind.BatchErrorStop, message, defaultAnswer: false, location);

    /// <summary>Creates a ?-switch save-confirmation prompt (default answer: true = allow save).</summary>
    public static InteractivePrompt ForConfirmBeforeSave(string targetName, SourceLocation? location = null)
    {
        if (string.IsNullOrWhiteSpace(targetName))
        {
            throw new ArgumentException("A save target name must not be empty.", nameof(targetName));
        }

        return new InteractivePrompt(
            InteractivePromptKind.ConfirmBeforeSave,
            string.Concat("Confirm save for '", targetName, "'?"),
            defaultAnswer: true,
            location);
    }

    /// <summary>Creates a $HITKEY pause prompt (default answer: true = continue).</summary>
    public static InteractivePrompt ForHitKey(string? message = null, SourceLocation? location = null) =>
        new(
            InteractivePromptKind.HitKey,
            string.IsNullOrWhiteSpace(message) ? "Hit any key to continue ($HITKEY)." : message,
            defaultAnswer: true,
            location);

    public bool Equals(InteractivePrompt? other) =>
        other is not null
        && Kind == other.Kind
        && DefaultAnswer == other.DefaultAnswer
        && string.Equals(Message, other.Message, StringComparison.Ordinal)
        && Nullable.Equals(Location, other.Location);

    public override bool Equals(object? obj) => obj is InteractivePrompt other && Equals(other);

    public override int GetHashCode() =>
        HashCode.Combine(Kind, DefaultAnswer, StringComparer.Ordinal.GetHashCode(Message), Location);

    public static bool operator ==(InteractivePrompt? left, InteractivePrompt? right) => Equals(left, right);

    public static bool operator !=(InteractivePrompt? left, InteractivePrompt? right) => !Equals(left, right);
}
