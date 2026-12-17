namespace OhmKitten.Linker.Domain;

/// <summary>ORG handling mode selected for a link operation (§2.4.2 a-d).</summary>
/// <remarks>
/// This mirrors <c>Options.LinkMode</c> without referencing the Options
/// assembly: sibling responsibilities must stay decoupled (§2.2), so the
/// session maps the option value onto <see cref="LinkRequest"/> instead.
/// </remarks>
public enum LinkPlacementMode
{
    IgnoreSingleOrg,
    SingleOrgBase,
    RespectAllOrg,
    IgnoreAllOrg
}
