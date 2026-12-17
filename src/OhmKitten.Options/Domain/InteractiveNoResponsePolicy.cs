namespace OhmKitten.Options.Domain;

/// <summary>Behavior when an interactive prompt receives no configured response (design decision Q6).</summary>
public enum InteractiveNoResponsePolicy
{
    UseDefaultResponse,
    ThrowException
}
