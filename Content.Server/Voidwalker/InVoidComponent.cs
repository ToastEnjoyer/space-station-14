namespace Content.Server.Voidwalker;

/// <summary>
/// Added to kidnapped victims while they are in the void realm. They are returned when <see cref="ReturnTime"/> passes.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class InVoidComponent : Component
{
    [DataField, AutoPausedField]
    public TimeSpan ReturnTime;
}
