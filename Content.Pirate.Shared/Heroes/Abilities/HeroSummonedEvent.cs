namespace Content.Pirate.Shared.Heroes.Abilities;

/// <summary>
/// Raised on an ability entity right after it is spawned, so its upgrades can be applied.
/// </summary>
[ByRefEvent]
public readonly record struct HeroSummonedEvent(EntityUid Hero, EntityUid Action);
