using Content.Shared.Damage.Systems;
using Content.Shared.Gravity;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Voidwalker;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Timing;
using Robust.Shared.Map;

namespace Content.Server.Voidwalker;

/// <summary>
/// Server side Voidwalker physiology: space camouflage, space regeneration,
/// planetary gravity damage and revealing on combat.
/// </summary>
public sealed partial class VoidwalkerPhysiologySystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private StealthSystem _stealth = default!;
    [Dependency] private TurfSystem _turf = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<VoidwalkerComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextTick = _timing.CurTime + ent.Comp.TickDelay;
        Dirty(ent);
    }

    public override void Initialize()
    {
        base.Initialize();
        // AttackedEvent / MeleeHitEvent are classes, not by-ref structs, so subscribe manually.
        SubscribeLocalEvent<VoidwalkerComponent, AttackedEvent>(OnAttacked);
        SubscribeLocalEvent<VoidwalkerComponent, MeleeHitEvent>(OnMeleeHit);
    }

    // Shatter into glass and leave a cosmic skull behind.
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<VoidwalkerComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        var coords = Transform(ent).Coordinates;
        Spawn(ent.Comp.SkullPrototype, coords);
        for (var i = 0; i < 3; i++)
            Spawn(ent.Comp.ShatterPrototype, coords);

        QueueDel(ent);
    }

    // We were hit: reveal.
    private void OnAttacked(EntityUid uid, VoidwalkerComponent comp, AttackedEvent args)
    {
        Reveal((uid, comp));
    }

    // We hit something: reveal.
    private void OnMeleeHit(EntityUid uid, VoidwalkerComponent comp, MeleeHitEvent args)
    {
        Reveal((uid, comp));
    }

    /// <summary>
    /// Temporarily drops the space camouflage.
    /// </summary>
    public void Reveal(Entity<VoidwalkerComponent> ent)
    {
        ent.Comp.LastCombat = _timing.CurTime;
        ent.Comp.RevealedUntil = _timing.CurTime + ent.Comp.RevealDuration;
        Dirty(ent);
        _stealth.SetEnabled(ent, false);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<VoidwalkerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            var dead = _mobState.IsDead(uid);
            var inSpace = IsInSpace(xform);

            if (inSpace != comp.InSpace)
            {
                comp.InSpace = inSpace;
                Dirty(uid, comp);
                _speed.RefreshMovementSpeedModifiers(uid);
            }

            // Camouflage: only in space, only when not recently revealed, never while dead.
            if (HasComp<StealthComponent>(uid))
                _stealth.SetEnabled(uid, !dead && (HasComp<VoidDivedComponent>(uid) || (inSpace && now >= comp.RevealedUntil)));

            if (dead || now < comp.NextTick)
                continue;

            comp.NextTick = now + comp.TickDelay;

            if (inSpace)
                _damageable.TryChangeDamage(uid, comp.SpaceHealing, ignoreResistances: true, interruptsDoAfters: false);

            if (IsOnPlanet(xform))
                _damageable.TryChangeDamage(uid, comp.PlanetDamage, ignoreResistances: true, interruptsDoAfters: false);
        }
    }

    /// <summary>
    /// True if the entity is off-grid or on an empty (space) tile.
    /// </summary>
    public bool IsInSpace(TransformComponent xform)
    {
        if (xform.GridUid == null)
            return true;

        return _turf.TryGetTileRef(xform.Coordinates, out var tile) && _turf.IsSpace(tile.Value);
    }

    /// <summary>
    /// True if the given coordinates are an empty (space) tile, or off any grid.
    /// </summary>
    public bool IsSpaceAt(EntityCoordinates coords)
    {
        return !_turf.TryGetTileRef(coords, out var tile) || _turf.IsSpace(tile.Value);
    }

    /// <summary>
    /// "Planetary" gravity is gravity that belongs to the map itself, as opposed to a station's gravity generator.
    /// </summary>
    public bool IsOnPlanet(TransformComponent xform)
    {
        return xform.MapUid is { } map
               && TryComp<GravityComponent>(map, out var gravity)
               && gravity.Enabled;
    }
}
