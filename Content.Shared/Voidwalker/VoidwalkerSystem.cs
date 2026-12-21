using Content.Shared.Movement.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Physics.Events;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Shared Voidwalker behaviour: phasing through glass and grilles, and gravity slowdown.
/// </summary>
public sealed partial class VoidwalkerSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    [SubscribeLocalEvent]
    private void OnPreventCollide(Entity<VoidwalkerComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled || !args.OurFixture.Hard || !args.OtherFixture.Hard)
            return;

        if (!_whitelist.IsWhitelistPass(ent.Comp.PassWhitelist, args.OtherEntity))
            return;

        // Live (powered) grilles still stop us. Unpowered ones do not.
        if (HasComp<VoidShockedComponent>(args.OtherEntity))
            return;

        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnRefreshSpeed(Entity<VoidwalkerComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!ent.Comp.InSpace)
            args.ModifySpeed(ent.Comp.GravitySpeedModifier);
    }
}
