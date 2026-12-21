using Robust.Shared.GameStates;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Added (by the server) to electrified entities, like grilles, that are carrying live current right now.
/// Voidwalkers cannot phase through these. Unpowered grilles don't have it, and can be walked straight through.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class VoidShockedComponent : Component;
