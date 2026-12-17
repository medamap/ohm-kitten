namespace OhmKitten.AssemblerCore.Application;

/// <summary>Kinds of interactive prompts mediated by <see cref="AssemblySession"/> (Q6, design v1.0 §8.1).</summary>
public enum InteractivePromptKind
{
    /// <summary>Switch B: asks whether to stop batch assembly after an error.</summary>
    BatchErrorStop = 1,

    /// <summary>Switch ?: asks for confirmation before saving output.</summary>
    ConfirmBeforeSave = 2,

    /// <summary>$HITKEY directive: pauses and waits for user acknowledgement.</summary>
    HitKey = 3
}
