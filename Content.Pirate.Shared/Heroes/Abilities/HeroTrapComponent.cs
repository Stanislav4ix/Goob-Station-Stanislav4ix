using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Shared.Heroes.Abilities;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class HeroTrapComponent : Component
{
    [DataField]
    public TimeSpan ArmDelay = TimeSpan.FromSeconds(0.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ArmAt;

    [DataField]
    public bool Armed;

    [DataField]
    public bool Sprung;

    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(0.1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;

    [DataField]
    public float Radius = 1.4f;

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan RootDuration = TimeSpan.FromSeconds(1.25);

    [DataField]
    public TimeSpan RevealDuration = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Multiplies the hero's damage against the revealed target.
    /// </summary>
    [DataField]
    public float RevealedDamageMultiplier = 1f;

    [DataField]
    public SoundSpecifier? ArmSound;

    [DataField]
    public SoundSpecifier? SpringSound;
}

[Serializable, NetSerializable]
public enum HeroTrapVisuals : byte
{
    Armed,
}
