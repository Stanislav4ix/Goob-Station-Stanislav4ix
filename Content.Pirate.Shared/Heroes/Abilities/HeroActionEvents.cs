using Content.Shared.Actions;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Pirate.Shared.Heroes.Abilities;

public sealed partial class HeroThrowActionEvent : WorldTargetActionEvent
{
    /// <summary>
    /// Must have <see cref="HeroSummonComponent"/>.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Proto;

    [DataField]
    public float Speed = 12f;

    [DataField]
    public float MaxDistance = 8f;

    [DataField]
    public bool BlockedByStance;
}

public sealed partial class HeroBlastActionEvent : WorldTargetActionEvent
{
    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// Dealt on top of <see cref="Damage"/> when the target is knocked into a wall.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier WallDamage = new();

    [DataField]
    public float Range = 7f;

    [DataField]
    public Angle Arc = Angle.FromDegrees(60);

    /// <summary>
    /// Knockback distance, and so also the furthest wall a target can be slammed into.
    /// </summary>
    [DataField]
    public float PushDistance = 4.9f;

    [DataField]
    public float PushSpeed = 12f;

    [DataField]
    public TimeSpan WallStun = TimeSpan.FromSeconds(0.6);

    [DataField]
    public SoundSpecifier? WallSound;
}

public sealed partial class HeroStanceActionEvent : InstantActionEvent
{
    /// <summary>
    /// Must have <see cref="Weapons.HeroStakeLauncherComponent"/>.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Launcher;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(15);
}
