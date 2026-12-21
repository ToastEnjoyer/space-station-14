using Content.Server.Administration;
using Content.Server.Chat.Managers;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Voidwalker;
using Content.Shared.Wall;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.Voidwalker;

/// <summary>
/// Active voidwalker abilities: Unsettle, Cosmic Dash, Cosmic Transmit and wall conversion.
/// </summary>
public sealed partial class VoidwalkerAbilitiesSystem : EntitySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private VoidwalkerPhysiologySystem _physiology = default!;

    // ------------------------------------------------------------------ Unsettle

    [SubscribeLocalEvent]
    private void OnUnsettle(Entity<VoidwalkerComponent> ent, ref VoidwalkerUnsettleActionEvent args)
    {
        if (args.Handled)
            return;

        var target = args.Target;
        if (!HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-unsettle-invalid"), ent, ent);
            return;
        }

        if (!CanStare(ent, target))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-unsettle-unseen"), ent, ent);
            return;
        }

        args.Handled = true;

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.UnsettleStareTime, new VoidwalkerUnsettleDoAfterEvent(), eventTarget: ent, target: target)
        {
            BreakOnMove = false,
            BreakOnDamage = false,
            NeedHand = false,
            DistanceThreshold = null,
            AttemptFrequency = AttemptFrequency.EveryTick, // re-check line of sight constantly
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("voidwalker-unsettle-start"), ent, ent);
    }

    /// <summary>
    /// We must stay in the target's sight, not be mid-fight, and the target must not be blind or dead.
    /// </summary>
    private bool CanStare(Entity<VoidwalkerComponent> ent, EntityUid target)
    {
        if (_mobState.IsDead(target))
            return false;

        return _examine.InRangeUnOccluded(target, ent, ent.Comp.UnsettleRange);
    }

    [SubscribeLocalEvent]
    private void OnUnsettleAttempt(Entity<VoidwalkerComponent> ent, ref DoAfterAttemptEvent<VoidwalkerUnsettleDoAfterEvent> args)
    {
        var target = args.DoAfter.Args.Target;
        var started = args.DoAfter.StartTime;

        if (target == null || !CanStare(ent, target.Value))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-unsettle-broken"), ent, ent);
            args.Cancel();
            return;
        }

        // Fighting breaks the stare.
        if (ent.Comp.LastCombat > started)
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-unsettle-combat"), ent, ent);
            args.Cancel();
        }
    }

    [SubscribeLocalEvent]
    private void OnUnsettleDoAfter(Entity<VoidwalkerComponent> ent, ref VoidwalkerUnsettleDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        _stun.TryAddParalyzeDuration(target, ent.Comp.UnsettleStunTime);
        _stamina.TakeStaminaDamage(target, ent.Comp.UnsettleStaminaDamage);
        _status.TryAddStatusEffectDuration(target, "StatusEffectSlurred", ent.Comp.UnsettleSlurTime);
        _movementMod.TryUpdateMovementSpeedModDuration(target, MovementModStatusSystem.FlashSlowdown, ent.Comp.UnsettleSlowTime, 0.5f);

        _popup.PopupEntity(Loc.GetString("voidwalker-unsettle-victim"), target, target, PopupType.LargeCaution);
        _physiology.Reveal(ent);
    }

    // ------------------------------------------------------------------ Cosmic Dash

    [SubscribeLocalEvent]
    private void OnDash(Entity<VoidwalkerComponent> ent, ref VoidwalkerDashActionEvent args)
    {
        if (args.Handled)
            return;

        // Only space is a valid destination.
        if (!_physiology.IsSpaceAt(args.Target))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-dash-invalid"), ent, ent);
            return;
        }

        args.Handled = true;

        _throwing.TryThrow(ent, args.Target, ent.Comp.DashSpeed, ent, pushbackRatio: 0f, recoil: false, animated: false, playSound: false, doSpin: false);
    }

    // ------------------------------------------------------------------ Cosmic Transmit

    [SubscribeLocalEvent]
    private void OnTransmit(Entity<VoidwalkerComponent> ent, ref VoidwalkerTransmitActionEvent args)
    {
        if (args.Handled)
            return;

        var target = args.Target;
        if (!_players.TryGetSessionByEntity(ent, out var mySession))
            return;

        if (!_players.TryGetSessionByEntity(target, out var theirSession))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-transmit-empty"), ent, ent);
            return;
        }

        args.Handled = true;

        _dialog.OpenDialog(mySession, Loc.GetString("voidwalker-transmit-title"), Loc.GetString("voidwalker-transmit-prompt"),
            (string message) =>
            {
                if (string.IsNullOrWhiteSpace(message) || TerminatingOrDeleted(ent) || TerminatingOrDeleted(target))
                    return;

                var escaped = FormattedMessage.EscapeText(message);
                var wrapped = Loc.GetString("voidwalker-transmit-message", ("message", escaped));
                var color = Color.FromHex("#b12bff");

                _chat.ChatMessageToOne(ChatChannel.Local, message, wrapped, ent, false, theirSession.Channel, color);
                _chat.ChatMessageToOne(ChatChannel.Local, message, wrapped, ent, false, mySession.Channel, color);
            });
    }

    // ------------------------------------------------------------------ Wall conversion

    [SubscribeLocalEvent]
    private void OnConvertWall(Entity<VoidwalkerComponent> ent, ref VoidwalkerConvertWallActionEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.WallConversions <= 0)
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-convert-no-charges"), ent, ent);
            return;
        }

        if (!IsConvertible(ent, args.Target))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-convert-too-strong"), ent, ent);
            return;
        }

        args.Handled = true;

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.ConvertDelay, new VoidwalkerConvertWallDoAfterEvent(), eventTarget: ent, target: args.Target)
        {
            BreakOnMove = true,
            BreakOnWeightlessMove = false,
            BreakOnDamage = true,
            NeedHand = false,
            DistanceThreshold = 2f,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("voidwalker-convert-start"), ent, ent);
    }

    private bool IsConvertible(Entity<VoidwalkerComponent> ent, EntityUid wall)
    {
        if (!HasComp<WallComponent>(wall) || MetaData(wall).EntityPrototype?.ID is not { } id)
            return false;

        return ent.Comp.ConvertibleWalls.Contains(id);
    }

    [SubscribeLocalEvent]
    private void OnConvertWallDoAfter(Entity<VoidwalkerComponent> ent, ref VoidwalkerConvertWallDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (ent.Comp.WallConversions <= 0 || !IsConvertible(ent, target))
            return;

        // The wall we clicked plus every convertible wall right next to it.
        var walls = new HashSet<EntityUid> { target };
        foreach (var neighbour in _lookup.GetEntitiesInRange<WallComponent>(Transform(target).Coordinates, 1.1f))
        {
            if (IsConvertible(ent, neighbour))
                walls.Add(neighbour);
        }

        foreach (var wall in walls)
        {
            var coords = Transform(wall).Coordinates;
            QueueDel(wall);
            Spawn(ent.Comp.VoidWindowPrototype, coords);
            Spawn("Grille", coords);
        }

        ent.Comp.WallConversions--;
    }
}
