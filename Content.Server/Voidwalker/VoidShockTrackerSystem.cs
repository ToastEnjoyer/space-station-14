using Content.Server.Electrocution;
using Content.Shared.Electrocution;
using Content.Shared.Voidwalker;
using Robust.Shared.Timing;

namespace Content.Server.Voidwalker;

/// <summary>
/// Keeps <see cref="VoidShockedComponent"/> in sync with whether electrified entities are actually live.
/// <see cref="ElectrifiedComponent.Enabled"/> is true on every grille whether or not it has power, so on its own it
/// can't tell us whether a grille would shock someone. The power check only exists on the server, hence this tracker.
/// </summary>
public sealed partial class VoidShockTrackerSystem : EntitySystem
{
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(0.5);
    private TimeSpan _next;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _next)
            return;

        _next = now + Interval;

        // Nothing can phase through grilles right now, so don't bother checking power on every grille.
        if (!AnyPhaser())
            return;

        var query = EntityQueryEnumerator<ElectrifiedComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var electrified, out var xform))
        {
            var live = _electrocution.IsPowered(uid, electrified, xform);
            var marked = HasComp<VoidShockedComponent>(uid);

            if (live && !marked)
                AddComp<VoidShockedComponent>(uid);
            else if (!live && marked)
                RemComp<VoidShockedComponent>(uid);
        }
    }

    private bool AnyPhaser()
    {
        var voidwalkers = EntityQueryEnumerator<VoidwalkerComponent>();
        if (voidwalkers.MoveNext(out _, out _))
            return true;

        var voided = EntityQueryEnumerator<VoidedComponent>();
        while (voided.MoveNext(out _, out var comp))
        {
            if (comp.Stable)
                return true;
        }

        return false;
    }
}
