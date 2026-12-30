using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Server.Heroes;

[RegisterComponent, AutoGenerateComponentPause, Access(typeof(HeroKillSystem))]
public sealed partial class HeroLastAttackerComponent : Component
{
    [DataField]
    public EntityUid Hero;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan HitTime;
}
