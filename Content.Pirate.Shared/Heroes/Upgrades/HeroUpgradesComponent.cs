using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Pirate.Shared.Heroes.Upgrades;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HeroUpgradesComponent : Component
{
    [DataField(required: true)]
    public List<HeroAbilityUpgrades> Abilities = new();

    [DataField, AutoNetworkedField]
    public int Points;

    [DataField, AutoNetworkedField]
    public int Kills;

    /// <summary>
    /// Bought tiers per entry of <see cref="Abilities"/>. Missing entries count as zero.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<int> Tiers = new();
}

[DataDefinition]
public sealed partial class HeroAbilityUpgrades
{
    [DataField(required: true)]
    public EntProtoId Action;

    [DataField(required: true)]
    public List<HeroUpgradeTier> Tiers = new();
}

[DataDefinition]
public sealed partial class HeroUpgradeTier
{
    [DataField]
    public int Cost = 1;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public List<HeroUpgradeEffect> Effects = new();
}
