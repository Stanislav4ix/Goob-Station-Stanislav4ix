using Content.Shared.Damage;
using Robust.Shared.Prototypes;

namespace Content.Pirate.Shared.Heroes.Upgrades;

[ImplicitDataDefinitionForInheritors]
public abstract partial class HeroUpgradeEffect;

public sealed partial class HeroUseDelayUpgrade : HeroUpgradeEffect
{
    [DataField(required: true)]
    public TimeSpan Reduction;
}

/// <summary>
/// Replaces components of the action, for example its <c>AutoRecharge</c>.
/// </summary>
public sealed partial class HeroActionComponentsUpgrade : HeroUpgradeEffect
{
    [DataField(required: true)]
    public ComponentRegistry Components = new();
}

public sealed partial class HeroChargesUpgrade : HeroUpgradeEffect
{
    [DataField]
    public int Charges = 1;
}

public sealed partial class HeroGrenadeUpgrade : HeroUpgradeEffect
{
    [DataField]
    public float Radius;

    [DataField]
    public TimeSpan BurnDuration;

    /// <summary>
    /// Added to the healing modifier, so a negative value lowers healing further.
    /// </summary>
    [DataField]
    public float HealingModifier;
}

public sealed partial class HeroBlastUpgrade : HeroUpgradeEffect
{
    [DataField]
    public DamageSpecifier? Damage;

    [DataField]
    public TimeSpan WallStun;

    /// <summary>
    /// After a wall slam, the hero's next heavy melee attack deals this damage as blessed damage.
    /// </summary>
    [DataField]
    public DamageSpecifier? BlessedMeleeDamage;

    [DataField]
    public float BlessedMeleeExecuteThreshold = 0.08f;
}

public sealed partial class HeroTrapUpgrade : HeroUpgradeEffect
{
    [DataField]
    public TimeSpan RootDuration;

    /// <summary>
    /// Multiplies the hero's damage against targets this trap revealed.
    /// </summary>
    [DataField]
    public float RevealedDamageMultiplier = 1f;
}

public sealed partial class HeroStanceUpgrade : HeroUpgradeEffect
{
    [DataField]
    public float SpeedModifier = 1f;

    [DataField]
    public DamageSpecifier? BlessedDamage;

    [DataField]
    public bool AllBlessed;
}
