namespace OhmKitten.AssemblerCore.Application;

/// <summary>How the session handles an interactive prompt when neither callback nor event responder answers (Q6).</summary>
public enum InteractiveNoResponseMode
{
    /// <summary>Use the prompt's deterministic default answer (confirm=true, batch-stop=false, hitkey=true).</summary>
    UseDefaultAnswer = 1,

    /// <summary>Throw <see cref="InteractiveNoResponseException"/>.</summary>
    ThrowException = 2
}
