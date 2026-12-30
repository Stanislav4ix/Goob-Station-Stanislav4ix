using Content.Pirate.Shared.Heroes.Upgrades;

namespace Content.Pirate.Shared.Heroes;

public sealed class HeroSystem : EntitySystem
{
    public bool IsAlly(EntityUid hero, EntityUid other)
    {
        if (hero == other)
            return true;

        return TryComp<HeroComponent>(hero, out var heroComp) &&
            heroComp.Team != null &&
            TryComp<HeroComponent>(other, out var otherComp) &&
            otherComp.Team == heroComp.Team;
    }

    public static int GetTier(HeroUpgradesComponent upgrades, int ability)
    {
        return ability < upgrades.Tiers.Count ? upgrades.Tiers[ability] : 0;
    }

    /// <summary>
    /// Effects of every bought tier of the ability that the action belongs to.
    /// </summary>
    public IEnumerable<T> GetUpgradeEffects<T>(EntityUid hero, EntityUid? action) where T : HeroUpgradeEffect
    {
        if (action == null ||
            !TryComp<HeroUpgradesComponent>(hero, out var upgrades) ||
            Prototype(action.Value) is not { } proto)
            yield break;

        for (var i = 0; i < upgrades.Abilities.Count; i++)
        {
            var ability = upgrades.Abilities[i];
            if (ability.Action != proto.ID)
                continue;

            var tier = Math.Min(GetTier(upgrades, i), ability.Tiers.Count);
            for (var t = 0; t < tier; t++)
            {
                foreach (var effect in ability.Tiers[t].Effects)
                {
                    if (effect is T typed)
                        yield return typed;
                }
            }
        }
    }
}
