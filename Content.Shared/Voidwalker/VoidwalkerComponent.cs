using Content.Shared.Damage;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Voidwalker;

/// <summary>
/// Marks an entity as a Voidwalker: an ambush predator that is nearly invisible and regenerates in space,
/// phases through unshocked windows and grilles, is slowed on the station and perishes on planets.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class VoidwalkerComponent : Component
{
    /// <summary>
    /// Whether the voidwalker is currently standing in space (no grid, or an empty tile).
    /// Updated by the server, networked so that movement speed is predicted correctly.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool InSpace;

    /// <summary>
    /// Speed multiplier applied while not in space.
    /// </summary>
    [DataField]
    public float GravitySpeedModifier = 0.6f;

    /// <summary>
    /// Healing applied once per <see cref="TickDelay"/> while in space. Use negative values.
    /// </summary>
    [DataField]
    public DamageSpecifier SpaceHealing = new();

    /// <summary>
    /// Damage applied once per <see cref="TickDelay"/> while standing on a map with planetary gravity.
    /// </summary>
    [DataField]
    public DamageSpecifier PlanetDamage = new();

    /// <summary>
    /// How long the voidwalker is revealed after attacking or being attacked.
    /// </summary>
    [DataField]
    public TimeSpan RevealDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Stealth is suppressed until this time.
    /// </summary>
    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan RevealedUntil;

    /// <summary>
    /// Time between healing / planet damage ticks.
    /// </summary>
    [DataField]
    public TimeSpan TickDelay = TimeSpan.FromSeconds(1);

    [DataField, AutoPausedField]
    public TimeSpan NextTick;

    /// <summary>
    /// Entities matching this whitelist can be phased through, unless they are electrified.
    /// </summary>
    [DataField]
    public EntityWhitelist? PassWhitelist;

    /// <summary>
    /// How long it takes to drag an incapacitated victim into the void.
    /// </summary>
    [DataField]
    public TimeSpan KidnapDelay = TimeSpan.FromSeconds(6);

    /// <summary>
    /// How long kidnapped victims stay in the void before being dumped back on the station.
    /// </summary>
    [DataField]
    public TimeSpan VoidDuration = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Spawned when the voidwalker dies.
    /// </summary>
    [DataField]
    public EntProtoId SkullPrototype = "CosmicSkull";

    /// <summary>
    /// Spawned in a small amount when the voidwalker shatters.
    /// </summary>
    [DataField]
    public EntProtoId ShatterPrototype = "ShardGlass";

    // ---- Unsettle ----

    [DataField]
    public float UnsettleRange = 9f;

    [DataField]
    public TimeSpan UnsettleStareTime = TimeSpan.FromSeconds(6);

    [DataField]
    public TimeSpan UnsettleStunTime = TimeSpan.FromSeconds(2);

    [DataField]
    public float UnsettleStaminaDamage = 80f;

    [DataField]
    public TimeSpan UnsettleSlurTime = TimeSpan.FromSeconds(20);

    [DataField]
    public TimeSpan UnsettleSlowTime = TimeSpan.FromSeconds(8);

    // ---- Cosmic Dash ----

    [DataField]
    public float DashSpeed = 25f;

    // ---- Wall conversion ----

    /// <summary>
    /// Conversions left. Starts at 2, and every successful kidnap grants one more.
    /// </summary>
    [DataField]
    public int WallConversions = 2;

    [DataField]
    public TimeSpan ConvertDelay = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Prototype of what a converted wall turns into.
    /// </summary>
    [DataField]
    public EntProtoId VoidWindowPrototype = "WindowVoid";

    /// <summary>
    /// Walls that can be converted ("non-reinforced iron or weaker").
    /// </summary>
    [DataField]
    public List<EntProtoId> ConvertibleWalls = new();

    // ---- Space dive ----

    [DataField]
    public TimeSpan DiveDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan SurfaceDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Last time this voidwalker attacked or was attacked. Server only.
    /// </summary>
    public TimeSpan LastCombat;
}
