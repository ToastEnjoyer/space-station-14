namespace Content.Server.Voidwalker;

/// <summary>
/// A voidwalker that has dived "under the station": intangible and hidden until it surfaces in space or nebula vomit.
/// </summary>
[RegisterComponent]
public sealed partial class VoidDivedComponent : Component
{
    /// <summary>
    /// Collision (layer, mask) per fixture before diving, so we can restore them.
    /// </summary>
    public Dictionary<string, (int Layer, int Mask)> SavedCollision = new();

    /// <summary>
    /// When standing on a surfacing tile, the moment we actually pop up.
    /// </summary>
    public TimeSpan? SurfaceAt;
}
