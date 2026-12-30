using Robust.Shared.GameStates;

namespace Content.Pirate.Shared.Heroes;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HeroComponent : Component
{
    /// <summary>
    /// Heroes sharing a team ignore each other's abilities. Null means everyone is an enemy.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string? Team;
}
