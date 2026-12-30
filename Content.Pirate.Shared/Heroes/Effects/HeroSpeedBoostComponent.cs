using Robust.Shared.GameStates;

namespace Content.Pirate.Shared.Heroes.Effects;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class HeroSpeedBoostComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Modifier = 1f;
}
