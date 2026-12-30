using Content.Shared.Damage;

namespace Content.Pirate.Shared.Heroes.Weapons;

[RegisterComponent]
public sealed partial class HeroStakeLauncherComponent : Component
{
    [DataField]
    public EntityUid? Hero;

    /// <summary>
    /// How long the launcher stays in hand after the last stake.
    /// </summary>
    [DataField]
    public TimeSpan StowDelay = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// Without it only the last stake is blessed.
    /// </summary>
    [DataField]
    public bool AllBlessed;

    [DataField]
    public DamageSpecifier? BonusBlessedDamage;
}
