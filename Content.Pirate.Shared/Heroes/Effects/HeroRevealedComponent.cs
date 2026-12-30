using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Pirate.Shared.Heroes.Effects;

/// <summary>
/// The entity is visible through walls to <see cref="Revealer"/> and their team.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class HeroRevealedComponent : Component
{
    // Stored as a net entity because the revealer can be deleted before this expires.
    [DataField, AutoNetworkedField]
    public NetEntity Revealer;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    [DataField]
    public float DamageMultiplier = 1f;
}
