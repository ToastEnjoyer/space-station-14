using Robust.Shared.GameStates;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Marks nebula vomit: voidwalkers can dive into it, surface from it and kidnap people standing on it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NebulaVomitComponent : Component;
