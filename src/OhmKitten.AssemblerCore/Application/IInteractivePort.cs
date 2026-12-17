namespace OhmKitten.AssemblerCore.Application;

/// <summary>
/// Application port mediating interactive prompts (B switch, ? switch, $HITKEY)
/// out of <see cref="AssemblySession"/> (Q6, design v1.0 §8.1).
/// </summary>
public interface IInteractivePort
{
    /// <summary>
    /// Requests a boolean decision for <paramref name="prompt"/> synchronously.
    /// </summary>
    /// <param name="prompt">The prompt to present; never null.</param>
    /// <returns>The resolved answer.</returns>
    bool Request(InteractivePrompt prompt);
}
