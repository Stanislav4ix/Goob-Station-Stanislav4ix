using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Shared.Heroes.Abilities;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class HeroGrenadeComponent : Component
{
    /// <summary>
    /// Counted from the first bounce or landing. A direct hit on an enemy skips it.
    /// </summary>
    [DataField]
    public TimeSpan Fuse = TimeSpan.FromSeconds(0.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? DetonateAt;

    [DataField]
    public bool Detonated;

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public float Radius = 3.15f;

    /// <summary>
    /// Dealt every <see cref="BurnInterval"/> and ignores resistances.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier BurnDamage = new();

    [DataField]
    public TimeSpan BurnDuration = TimeSpan.FromSeconds(3.5);

    [DataField]
    public TimeSpan BurnInterval = TimeSpan.FromSeconds(0.5);

    [DataField]
    public float BurnRadius = 3.15f;

    [DataField]
    public float HealingModifier = 0.7f;

    [DataField]
    public EntProtoId? BurnEffect;

    [DataField]
    public EntProtoId? DetonateEffect;

    [DataField]
    public SoundSpecifier? DetonateSound;
}
