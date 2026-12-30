using Content.Shared.DoAfter;
using Content.Shared.Interaction.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;

namespace Content.Pirate.Shared.Heroes.Weapons;

public sealed class HeroReloadSystem : EntitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedGunSystem _gun = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroReloadComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<HeroReloadComponent, GunShotEvent>(OnGunShot);
        SubscribeLocalEvent<HeroReloadComponent, ShotAttemptedEvent>(OnShotAttempted);
        SubscribeLocalEvent<HeroReloadComponent, HeroReloadDoAfterEvent>(OnReloaded);
    }

    private void OnUseInHand(Entity<HeroReloadComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = TryReload(ent, args.User);
    }

    private void OnGunShot(Entity<HeroReloadComponent> ent, ref GunShotEvent args)
    {
        if (TryComp<BasicEntityAmmoProviderComponent>(ent, out var ammo) && ammo.Count == 0)
            TryReload(ent, args.User);
    }

    private void OnShotAttempted(Entity<HeroReloadComponent> ent, ref ShotAttemptedEvent args)
    {
        if (ent.Comp.Reloading)
            args.Cancel();
    }

    private bool TryReload(Entity<HeroReloadComponent> ent, EntityUid user)
    {
        if (!TryComp<BasicEntityAmmoProviderComponent>(ent, out var ammo) ||
            ammo.Count == null ||
            ammo.Count >= ammo.Capacity)
            return false;

        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.Delay, new HeroReloadDoAfterEvent(), ent, used: ent)
        {
            NeedHand = true,
            MultiplyDelay = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        ent.Comp.Reloading = true;
        Dirty(ent);
        _audio.PlayPredicted(ent.Comp.StartSound, ent, user);
        return true;
    }

    private void OnReloaded(Entity<HeroReloadComponent> ent, ref HeroReloadDoAfterEvent args)
    {
        ent.Comp.Reloading = false;
        Dirty(ent);

        if (args.Cancelled || args.Handled || !TryComp<BasicEntityAmmoProviderComponent>(ent, out var ammo) ||
            ammo.Capacity is not { } capacity)
            return;

        args.Handled = true;
        _gun.UpdateBasicEntityAmmoCount((ent.Owner, ammo), capacity);
        _audio.PlayPredicted(ent.Comp.EndSound, ent, args.User);
    }
}
