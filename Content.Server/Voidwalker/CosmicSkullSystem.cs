using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Mobs.Components;
using Content.Shared.Voidwalker;

namespace Content.Server.Voidwalker;

/// <summary>
/// Staring into a cosmic skull gives the stable Voided curse.
/// </summary>
public sealed partial class CosmicSkullSystem : EntitySystem
{
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnActivate(Entity<CosmicSkullComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;

        if (HasComp<VoidwalkerComponent>(args.User))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-skull-voidwalker"), args.User, args.User, PopupType.LargeCaution);
            return;
        }

        if (!HasComp<MobStateComponent>(args.User))
            return;

        _popup.PopupEntity(Loc.GetString("voidwalker-skull-stare"), args.User, args.User);

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.StareTime, new CosmicSkullDoAfterEvent(), eventTarget: ent, target: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<CosmicSkullComponent> ent, ref CosmicSkullDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        var user = args.User;
        var voided = EnsureComp<VoidedComponent>(user);
        voided.Stable = true;
        voided.PassWhitelist = ent.Comp.PassWhitelist;
        Dirty(user, voided);

        _popup.PopupEntity(Loc.GetString("voidwalker-skull-opened"), user, user, PopupType.LargeCaution);
        QueueDel(ent);
    }
}
