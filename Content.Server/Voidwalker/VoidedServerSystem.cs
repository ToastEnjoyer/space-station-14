using Content.Server.Popups;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Mobs;
using Content.Shared.Stunnable;
using Content.Shared.Voidwalker;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.Voidwalker;

/// <summary>
/// Server side of the Voided curse: pacifies, keeps unstable victims out of space and lifts the curse on planets.
/// </summary>
public sealed partial class VoidedServerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private VoidwalkerPhysiologySystem _physiology = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<VoidedComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<PacifiedComponent>(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemove(Entity<VoidedComponent> ent, ref ComponentRemove args)
    {
        RemComp<PacifiedComponent>(ent);
    }

    // Dying under a planet's gravity breaks the curse.
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<VoidedComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead && _physiology.IsOnPlanet(Transform(ent)))
            RemComp<VoidedComponent>(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<VoidedComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            // Unstable voided occasionally throw up nebula vomit, which voidwalkers can dive into and kidnap from.
            var now = _timing.CurTime;
            if (!comp.Stable && !HasComp<InVoidComponent>(uid) && now >= comp.NextVomit)
            {
                comp.NextVomit = now + TimeSpan.FromSeconds(1);
                if (_random.Prob(0.02f))
                {
                    Spawn("NebulaVomit", xform.Coordinates);
                    _stun.TryAddParalyzeDuration(uid, TimeSpan.FromSeconds(2));
                    _popup.PopupEntity(Loc.GetString("voidwalker-voided-vomit"), uid, uid);
                }
            }

            // Stable voided may go anywhere; so may anyone currently in the void realm.
            if (comp.Stable || HasComp<InVoidComponent>(uid))
                continue;

            if (!_physiology.IsInSpace(xform))
            {
                comp.LastSafe = xform.Coordinates;
                continue;
            }

            if (comp.LastSafe is not { } safe)
                continue;

            _transform.SetCoordinates(uid, safe);
            _popup.PopupEntity(Loc.GetString("voidwalker-voided-no-space"), uid, uid);
        }
    }
}
