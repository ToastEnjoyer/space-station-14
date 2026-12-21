using Content.Shared.Atmos;
using Content.Shared.Speech;
using Content.Shared.Whitelist;
using Robust.Shared.Physics.Events;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Shared effects of the Voided curse: muteness, and for the stable variant glass phasing and pressure immunity.
/// </summary>
public sealed partial class VoidedSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<VoidedComponent, SpeakAttemptEvent>(OnSpeakAttempt);
    }

    private void OnSpeakAttempt(Entity<VoidedComponent> ent, ref SpeakAttemptEvent args)
    {
        args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnPreventCollide(Entity<VoidedComponent> ent, ref PreventCollideEvent args)
    {
        if (!ent.Comp.Stable || args.Cancelled || !args.OurFixture.Hard || !args.OtherFixture.Hard)
            return;

        if (!_whitelist.IsWhitelistPass(ent.Comp.PassWhitelist, args.OtherEntity))
            return;

        // Live (powered) grilles still stop us. Unpowered ones do not.
        if (HasComp<VoidShockedComponent>(args.OtherEntity))
            return;

        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnRefreshPressureImmunity(Entity<VoidedComponent> ent, ref RefreshPressureImmunityEvent args)
    {
        if (ent.Comp.Stable)
            args.IsImmune = true;
    }
}
