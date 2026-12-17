namespace OhmKitten.AssemblerCore.Application;

/// <summary>Thrown when an interactive prompt receives no response under <see cref="InteractiveNoResponseMode.ThrowException"/>.</summary>
public sealed class InteractiveNoResponseException : InvalidOperationException
{
    public InteractiveNoResponseException(InteractivePrompt prompt)
        : base(BuildMessage(prompt))
    {
        Prompt = prompt;
    }

    public InteractivePrompt Prompt { get; }

    private static string BuildMessage(InteractivePrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        return string.Concat("No response was provided for interactive prompt (", prompt.Kind, "): ", prompt.Message);
    }
}
