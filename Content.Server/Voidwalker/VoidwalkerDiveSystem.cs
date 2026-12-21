using Content.Shared.Doors.Components;
using Content.Shared.DoAfter;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Voidwalker;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server.Voidwalker;

/// <summary>
/// Space Dive: bump into a wall while in space to slip under the station, or dive into nebula vomit.
/// While diving you are intangible and hidden. You surface by walking onto space or nebula vomit.
/// </summary>
public sealed partial class VoidwalkerDiveSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private VoidwalkerPhysiologySystem _physiology = default!;

    public override void Initialize()
    {
        base.Initialize();
        // GetVerbsEvent is a class, so subscribe manually.
        SubscribeLocalEvent<NebulaVomitComponent, GetVerbsEvent<AlternativeVerb>>(OnVomitVerbs);
    }

    // ------------------------------------------------------------------ Entering

    [SubscribeLocalEvent]
    private void OnBump(Entity<VoidwalkerComponent> ent, ref StartCollideEvent args)
    {
        if (!ent.Comp.InSpace || HasComp<VoidDivedComponent>(ent))
            return;

        // Only anchored/static structures, and doors are annoying so skip them.
        if (args.OtherBody.BodyType != BodyType.Static || HasComp<DoorComponent>(args.OtherEntity))
            return;

        StartDive(ent, args.OtherEntity, ent.Comp.DiveDelay);
    }

    private void OnVomitVerbs(EntityUid vomit, NebulaVomitComponent comp, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !TryComp<VoidwalkerComponent>(args.User, out var voidwalker))
            return;

        if (HasComp<VoidDivedComponent>(args.User))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("voidwalker-dive-vomit-verb"),
            Priority = 2,
            Act = () => StartDive((user, voidwalker), vomit, TimeSpan.FromSeconds(1)),
        });
    }

    private void StartDive(Entity<VoidwalkerComponent> ent, EntityUid target, TimeSpan delay)
    {
        var args = new DoAfterArgs(EntityManager, ent, delay, new VoidwalkerDiveDoAfterEvent(), eventTarget: ent, target: target)
        {
            BreakOnMove = true,
            BreakOnWeightlessMove = false,
            NeedHand = false,
            DistanceThreshold = 2f,
        };

        _doAfter.TryStartDoAfter(args);
    }

    [SubscribeLocalEvent]
    private void OnDiveDoAfter(Entity<VoidwalkerComponent> ent, ref VoidwalkerDiveDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || HasComp<VoidDivedComponent>(ent))
            return;

        args.Handled = true;

        // Diving into nebula vomit consumes it.
        if (args.Target is { } target && HasComp<NebulaVomitComponent>(target))
            QueueDel(target);

        Dive(ent);
    }

    private void Dive(Entity<VoidwalkerComponent> ent)
    {
        var dived = EnsureComp<VoidDivedComponent>(ent);

        // Become intangible.
        if (TryComp<FixturesComponent>(ent, out var fixtures))
        {
            foreach (var (id, fixture) in fixtures.Fixtures)
            {
                dived.SavedCollision[id] = (fixture.CollisionLayer, fixture.CollisionMask);
                _physics.SetCollisionMask(ent, id, fixture, 0, fixtures);
                _physics.SetCollisionLayer(ent, id, fixture, 0, fixtures);
            }
        }

        _popup.PopupEntity(Loc.GetString("voidwalker-dive-enter"), ent, ent);
    }

    // ------------------------------------------------------------------ Surfacing

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<VoidDivedComponent, VoidwalkerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var dived, out var voidwalker, out var xform))
        {
            var canSurface = _physiology.IsInSpace(xform)
                             || _lookup.GetEntitiesInRange<NebulaVomitComponent>(xform.Coordinates, 0.6f).Count > 0;

            if (!canSurface)
            {
                dived.SurfaceAt = null;
                continue;
            }

            dived.SurfaceAt ??= now + voidwalker.SurfaceDelay;
            if (now >= dived.SurfaceAt)
                Surface((uid, dived));
        }
    }

    private void Surface(Entity<VoidDivedComponent> ent)
    {
        if (TryComp<FixturesComponent>(ent, out var fixtures))
        {
            foreach (var (id, (layer, mask)) in ent.Comp.SavedCollision)
            {
                if (!fixtures.Fixtures.TryGetValue(id, out var fixture))
                    continue;

                _physics.SetCollisionMask(ent, id, fixture, mask, fixtures);
                _physics.SetCollisionLayer(ent, id, fixture, layer, fixtures);
            }
        }

        RemComp<VoidDivedComponent>(ent);
        _popup.PopupEntity(Loc.GetString("voidwalker-dive-surface"), ent, ent);
    }

    // ------------------------------------------------------------------ Restrictions while diving

    [SubscribeLocalEvent]
    private void OnAttemptMelee(Entity<VoidDivedComponent> ent, ref AttemptMeleeEvent args)
    {
        args.Cancelled = true;
        args.Message = Loc.GetString("voidwalker-dive-no-attack");
    }

    [SubscribeLocalEvent]
    private void OnPickupAttempt(Entity<VoidDivedComponent> ent, ref PickupAttemptEvent args)
    {
        args.Cancel();
    }
}
