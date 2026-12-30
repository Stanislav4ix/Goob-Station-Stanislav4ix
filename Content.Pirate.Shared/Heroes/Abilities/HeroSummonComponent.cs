namespace Content.Pirate.Shared.Heroes.Abilities;

/// <summary>
/// Remembers which hero an ability entity belongs to.
/// </summary>
[RegisterComponent]
public sealed partial class HeroSummonComponent : Component
{
    [DataField]
    public EntityUid? Hero;
}
