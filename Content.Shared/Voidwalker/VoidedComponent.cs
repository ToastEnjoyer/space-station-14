using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared.Voidwalker;

/// <summary>
/// The Voided curse: carried by anyone a voidwalker has kidnapped.
/// The victim is muted, pacified and cannot enter space. It is lifted by dying on a planet.
/// The <see cref="Stable"/> variant (from staring into a cosmic skull) grants space immunity and
/// glass phasing, but keeps the victim mute.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VoidedComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Stable;

    /// <summary>
    /// Entities that a stable voided can phase through. Copied from the cosmic skull.
    /// </summary>
    [DataField]
    public EntityWhitelist? PassWhitelist;

    /// <summary>
    /// Last place the victim stood that was not space. Server only.
    /// </summary>
    public EntityCoordinates? LastSafe;

    /// <summary>
    /// Next time we roll for a nebula vomit. Server only.
    /// </summary>
    public TimeSpan NextVomit;
}
