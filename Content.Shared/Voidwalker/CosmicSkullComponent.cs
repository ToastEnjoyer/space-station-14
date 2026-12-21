using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Dropped by a dead voidwalker. Staring into it gives the user the stable Voided curse.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CosmicSkullComponent : Component
{
    [DataField]
    public TimeSpan StareTime = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Passed on to the stable <see cref="VoidedComponent"/>.
    /// </summary>
    [DataField]
    public EntityWhitelist? PassWhitelist;
}
