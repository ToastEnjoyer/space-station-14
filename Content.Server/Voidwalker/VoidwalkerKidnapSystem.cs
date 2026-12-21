using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.DoAfter;
using Content.Shared.GameTicking;
using Content.Shared.Gravity;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Station.Systems;
using Content.Shared.Verbs;
using Content.Shared.Voidwalker;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server.Voidwalker;

/// <summary>
/// Lets voidwalkers drag incapacitated people in space into the void, and returns them (cursed) afterwards.
/// </summary>
public sealed partial class VoidwalkerKidnapSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private VoidwalkerPhysiologySystem _physiology = default!;

    /// <summary>
    /// The void room is a square of tiles from -VoidRadius to +VoidRadius, ringed with walls.
    /// </summary>
    private const int VoidRadius = 5;

    private EntityUid? _voidMap;

    public override void Initialize()
    {
        base.Initialize();
        // GetVerbsEvent and RoundRestartCleanupEvent are classes, so subscribe manually.
        SubscribeLocalEvent<MobStateComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _voidMap = null);
    }

    private void OnGetVerbs(EntityUid target, MobStateComponent comp, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (!TryComp<VoidwalkerComponent>(args.User, out var voidwalker) || !CanKidnap(target))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("voidwalker-kidnap-verb"),
            Priority = 2,
            Act = () => StartKidnap((user, voidwalker), target),
        });
    }

    private bool CanKidnap(EntityUid target)
    {
        if (!HasComp<HumanoidProfileComponent>(target) || HasComp<VoidedComponent>(target))
            return false;

        if (!_mobState.IsIncapacitated(target) || _mobState.IsDead(target))
            return false;

        // Voidwalkers can only take people from space, or from nebula vomit.
        return _physiology.IsInSpace(Transform(target)) || OnVomit(target);
    }

    private bool OnVomit(EntityUid target)
    {
        return _lookup.GetEntitiesInRange<NebulaVomitComponent>(Transform(target).Coordinates, 0.6f).Count > 0;
    }

    private void StartKidnap(Entity<VoidwalkerComponent> ent, EntityUid target)
    {
        var args = new DoAfterArgs(EntityManager, ent, ent.Comp.KidnapDelay, new VoidwalkerKidnapDoAfterEvent(), eventTarget: ent, target: target)
        {
            BreakOnMove = true,
            BreakOnWeightlessMove = false, // we are floating in space, drifting is fine
            BreakOnDamage = true,
            NeedHand = false,
            DistanceThreshold = 2f,
        };

        _doAfter.TryStartDoAfter(args);
    }

    [SubscribeLocalEvent]
    private void OnKidnapDoAfter(Entity<VoidwalkerComponent> ent, ref VoidwalkerKidnapDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } victim)
            return;

        args.Handled = true;

        // The victim must still be a valid target.
        if (!CanKidnap(victim))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-kidnap-failed"), ent, ent);
            return;
        }

        Kidnap(ent, victim);
    }

    private void Kidnap(Entity<VoidwalkerComponent> voidwalker, EntityUid victim)
    {
        EnsureComp<VoidedComponent>(victim);
        voidwalker.Comp.WallConversions++;

        // Patch them up: they are about to wake up somewhere else.
        RaiseLocalEvent(victim, new RejuvenateEvent());

        var inVoid = EnsureComp<InVoidComponent>(victim);
        inVoid.ReturnTime = _timing.CurTime + voidwalker.Comp.VoidDuration;

        _transform.SetCoordinates(victim, GetVoidSpawn());
        _popup.PopupEntity(Loc.GetString("voidwalker-kidnap-victim"), victim, victim, PopupType.LargeCaution);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<InVoidComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.ReturnTime)
                continue;

            if (!_station.TryFindRandomTile(out _, out _, out _, out var coords))
                continue; // no station to return to, try again next tick

            RemComp<InVoidComponent>(uid);
            RaiseLocalEvent(uid, new RejuvenateEvent()); // undo anything the void did to them
            _transform.SetCoordinates(uid, coords);
            _popup.PopupEntity(Loc.GetString("voidwalker-kidnap-return"), uid, uid, PopupType.LargeCaution);
        }
    }

    /// <summary>
    /// Gets (creating on first use) the middle of the void room.
    /// </summary>
    private EntityCoordinates GetVoidSpawn()
    {
        if (_voidMap is not { } map || TerminatingOrDeleted(map))
            { map = CreateVoid(); _voidMap = map; }

        return new EntityCoordinates(map, new Vector2(0.5f, 0.5f));
    }

    private EntityUid CreateVoid()
    {
        // As with salvage maps the map entity itself is the grid, so the map atmosphere applies to its tiles.
        var mapUid = _map.CreateMap(out _);
        var gridComp = EnsureComp<MapGridComponent>(mapUid);
        var grid = new Entity<MapGridComponent>(mapUid, gridComp);

        var gravity = EnsureComp<GravityComponent>(mapUid);
        gravity.Enabled = true;
        gravity.Inherent = true;
        Dirty(mapUid, gravity);

        var light = EnsureComp<MapLightComponent>(mapUid);
        light.AmbientLightColor = Color.FromHex("#2a1a4d");
        Dirty(mapUid, light);

        var moles = new float[Atmospherics.AdjustedNumberOfGases];
        moles[(int)Gas.Oxygen] = 21.824779f;
        moles[(int)Gas.Nitrogen] = 82.10312f;
        var atmos = EnsureComp<MapAtmosphereComponent>(mapUid);
        _atmos.SetMapSpace(mapUid, false, atmos);
        _atmos.SetMapGasMixture(mapUid, new GasMixture(moles, Atmospherics.T20C), atmos);

        var tileId = _tileDefs["FloorDark"].TileId;
        var tiles = new List<(Vector2i, Tile)>();
        for (var x = -VoidRadius; x <= VoidRadius; x++)
        {
            for (var y = -VoidRadius; y <= VoidRadius; y++)
            {
                tiles.Add((new Vector2i(x, y), new Tile(tileId)));
            }
        }

        _map.SetTiles(grid, tiles);

        for (var x = -VoidRadius; x <= VoidRadius; x++)
        {
            for (var y = -VoidRadius; y <= VoidRadius; y++)
            {
                if (Math.Abs(x) != VoidRadius && Math.Abs(y) != VoidRadius)
                    continue;

                Spawn("WallSolid", new EntityCoordinates(mapUid, new Vector2(x + 0.5f, y + 0.5f)));
            }
        }

        return mapUid;
    }
}
