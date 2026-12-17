namespace OhmKitten.AssemblerCore.Application;

/// <summary>Messaging-style event payload allowing a subscriber to answer an interactive prompt synchronously.</summary>
public sealed class InteractivePromptEventArgs : EventArgs
{
    private bool _hasResponse;
    private bool _answer;

    public InteractivePromptEventArgs(InteractivePrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        Prompt = prompt;
    }

    public InteractivePrompt Prompt { get; }

    public bool HasResponse => _hasResponse;

    public bool Answer => _answer;

    /// <summary>Records the subscriber's response to the prompt.</summary>
    public void Respond(bool answer)
    {
        _answer = answer;
        _hasResponse = true;
    }
}
