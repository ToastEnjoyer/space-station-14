using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Finished dragging a victim into the void.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class VoidwalkerKidnapDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Finished staring into a cosmic skull.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class CosmicSkullDoAfterEvent : SimpleDoAfterEvent;
