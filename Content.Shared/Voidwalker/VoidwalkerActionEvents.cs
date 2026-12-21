using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Stare down a target to stun, slow and slur them.
/// </summary>
public sealed partial class VoidwalkerUnsettleActionEvent : EntityTargetActionEvent;

/// <summary>
/// Dash to a tile of space.
/// </summary>
public sealed partial class VoidwalkerDashActionEvent : WorldTargetActionEvent;

/// <summary>
/// Send a message straight into someone's head.
/// </summary>
public sealed partial class VoidwalkerTransmitActionEvent : EntityTargetActionEvent;

/// <summary>
/// Convert a wall (and its neighbours) into void windows.
/// </summary>
public sealed partial class VoidwalkerConvertWallActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerUnsettleDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerConvertWallDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerDiveDoAfterEvent : SimpleDoAfterEvent;
