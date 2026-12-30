using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Server.Heroes;

/// <summary>
/// The entity has been knocked towards a wall and will hit it at <see cref="ImpactAt"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(HeroBlastAbilitySystem))]
public sealed partial class HeroWallSlamComponent : Component
{
    [DataField]
    public EntityUid Hero;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ImpactAt;

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Stun;

    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public DamageSpecifier? BlessedMeleeDamage;

    [DataField]
    public float BlessedMeleeExecuteThreshold;
}
