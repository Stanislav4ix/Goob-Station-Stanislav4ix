using Content.Shared.Damage;

namespace Content.Pirate.Server.Heroes;

/// <summary>
/// The hero's next heavy melee attack deals blessed damage.
/// </summary>
[RegisterComponent, Access(typeof(HeroBlastAbilitySystem))]
public sealed partial class HeroBlessedMeleeComponent : Component
{
    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public float ExecuteThreshold;
}
