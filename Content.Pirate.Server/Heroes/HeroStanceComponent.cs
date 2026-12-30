using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Server.Heroes;

/// <summary>
/// The hero is holding a temporary ability weapon, which is deleted with this component.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(HeroStanceSystem))]
public sealed partial class HeroStanceComponent : Component
{
    [DataField]
    public EntityUid? Launcher;

    [DataField]
    public string? PreviousHand;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;
}
