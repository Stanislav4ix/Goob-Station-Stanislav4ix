using Content.Shared.Damage;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Server.Heroes;

/// <summary>
/// Periodically damages every enemy of <see cref="Hero"/> around this entity, itself included.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(HeroGrenadeSystem))]
public sealed partial class HeroBurningComponent : Component
{
    [DataField]
    public EntityUid Hero;

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public float Radius;

    [DataField]
    public TimeSpan Interval;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// Healing modifier the target already had, for example from its species. Null if it had none.
    /// </summary>
    [DataField]
    public float? PreviousHealingModifier;

    [DataField]
    public EntityUid? Effect;
}
