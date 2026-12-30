using Content.Shared.Actions;
using Robust.Shared.Serialization;

namespace Content.Pirate.Shared.Heroes.Upgrades;

public sealed partial class HeroOpenUpgradesActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed class HeroOpenUpgradeMenuEvent(NetEntity hero) : EntityEventArgs
{
    public readonly NetEntity Hero = hero;
}

[Serializable, NetSerializable]
public sealed class HeroBuyUpgradeEvent(int ability) : EntityEventArgs
{
    public readonly int Ability = ability;
}
