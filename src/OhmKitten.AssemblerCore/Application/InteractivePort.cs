namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Dual-mode Q6 interactive port supporting both synchronous callbacks and
/// messaging-style event subscriptions, with configurable unanswered-prompt
/// behavior (design v1.0 §8.1).
/// </summary>
public sealed class InteractivePort : IInteractivePort
{
    private readonly Func<InteractivePrompt, bool?>? _callback;

    public InteractivePort(
        InteractiveNoResponseMode noResponseMode = InteractiveNoResponseMode.UseDefaultAnswer,
        Func<InteractivePrompt, bool?>? callback = null)
    {
        if (!Enum.IsDefined(typeof(InteractiveNoResponseMode), noResponseMode))
        {
            throw new ArgumentOutOfRangeException(nameof(noResponseMode), noResponseMode, "Unknown interactive no-response mode.");
        }

        NoResponseMode = noResponseMode;
        _callback = callback;
    }

    public InteractiveNoResponseMode NoResponseMode { get; }

    /// <summary>Messaging-style event raised when no callback answered the prompt.</summary>
    public event EventHandler<InteractivePromptEventArgs>? PromptRequested;

    /// <summary>Creates a port backed by a synchronous callback delegate.</summary>
    public static InteractivePort FromCallback(
        Func<InteractivePrompt, bool> callback,
        InteractiveNoResponseMode noResponseMode = InteractiveNoResponseMode.UseDefaultAnswer)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return new InteractivePort(noResponseMode, prompt => callback(prompt));
    }

    /// <inheritdoc />
    public bool Request(InteractivePrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);

        if (_callback is not null)
        {
            var callbackAnswer = _callback(prompt);
            if (callbackAnswer.HasValue)
            {
                return callbackAnswer.Value;
            }
        }

        var handler = PromptRequested;
        if (handler is not null)
        {
            var args = new InteractivePromptEventArgs(prompt);
            handler.Invoke(this, args);
            if (args.HasResponse)
            {
                return args.Answer;
            }
        }

        return NoResponseMode switch
        {
            InteractiveNoResponseMode.UseDefaultAnswer => prompt.DefaultAnswer,
            InteractiveNoResponseMode.ThrowException => throw new InteractiveNoResponseException(prompt),
            _ => throw new ArgumentOutOfRangeException(nameof(NoResponseMode), NoResponseMode, "Unknown interactive no-response mode.")
        };
    }
}
