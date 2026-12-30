using Content.Shared.Damage;

namespace Content.Pirate.Shared.Heroes.Weapons;

[RegisterComponent]
public sealed partial class HeroStakeComponent : Component
{
    [DataField]
    public bool Blessed;

    /// <summary>
    /// Extra damage of a blessed stake. Ignores resistances.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier BlessedDamage = new();

    /// <summary>
    /// A blessed stake kills targets left with less than this fraction of their health.
    /// </summary>
    [DataField]
    public float ExecuteThreshold = 0.08f;
}
