using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Pirate.Shared.Heroes.Weapons;

/// <summary>
/// Refills the whole <see cref="Content.Shared.Weapons.Ranged.Components.BasicEntityAmmoProviderComponent"/>
/// without spending any ammo items.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HeroReloadComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2.8);

    [DataField, AutoNetworkedField]
    public bool Reloading;

    [DataField]
    public SoundSpecifier? StartSound;

    [DataField]
    public SoundSpecifier? EndSound;
}

[Serializable, NetSerializable]
public sealed partial class HeroReloadDoAfterEvent : SimpleDoAfterEvent;
