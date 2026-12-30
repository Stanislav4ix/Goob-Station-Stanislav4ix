using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Abilities;
using Content.Pirate.Shared.Heroes.Effects;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Pirate.Shared.Heroes.Weapons;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Timing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroStanceSystem : EntitySystem
{
    [Dependency] private readonly HeroCombatSystem _combat = default!;
    [Dependency] private readonly HeroSpeedBoostSystem _speed = default!;
    [Dependency] private readonly HeroSystem _hero = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    private readonly List<(EntityUid Target, EntityUid Hero, HeroStakeComponent Stake)> _blessedHits = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroComponent, HeroStanceActionEvent>(OnStance);
        SubscribeLocalEvent<HeroStanceComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<HeroStanceComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<HeroStakeLauncherComponent, AmmoShotEvent>(OnAmmoShot);
        SubscribeLocalEvent<HeroStakeComponent, ProjectileHitEvent>(OnStakeHit);
    }

    private void OnStance(Entity<HeroComponent> ent, ref HeroStanceActionEvent args)
    {
        if (args.Handled || HasComp<HeroStanceComponent>(ent))
            return;

        if (!_hands.TryGetEmptyHand(ent.Owner, out var hand))
        {
            _popup.PopupEntity(Loc.GetString("hero-ability-need-free-hand"), ent, ent);
            return;
        }

        var launcher = Spawn(args.Launcher, Transform(ent).Coordinates);
        if (!_hands.TryPickup(ent, launcher, hand, checkActionBlocker: false, animate: false))
        {
            QueueDel(launcher);
            return;
        }

        args.Handled = true;
        var previousHand = _hands.GetActiveHand(ent.Owner);
        _hands.TrySetActiveHand(ent.Owner, hand);
        var launcherComp = EnsureComp<HeroStakeLauncherComponent>(launcher);
        launcherComp.Hero = ent;

        var speed = 1f;
        foreach (var upgrade in _hero.GetUpgradeEffects<HeroStanceUpgrade>(ent, args.Action))
        {
            speed *= upgrade.SpeedModifier;
            launcherComp.AllBlessed |= upgrade.AllBlessed;
            if (upgrade.BlessedDamage != null)
                launcherComp.BonusBlessedDamage = launcherComp.BonusBlessedDamage == null
                    ? upgrade.BlessedDamage
                    : launcherComp.BonusBlessedDamage + upgrade.BlessedDamage;
        }

        if (speed != 1f)
            _speed.SetModifier(ent, speed);

        var stance = AddComp<HeroStanceComponent>(ent);
        stance.Launcher = launcher;
        stance.PreviousHand = previousHand;
        stance.EndTime = _timing.CurTime + args.Duration;
    }

    private void OnAmmoShot(Entity<HeroStakeLauncherComponent> ent, ref AmmoShotEvent args)
    {
        if (!TryComp<BasicEntityAmmoProviderComponent>(ent, out var ammo))
            return;

        var lastStake = ammo.Count == 0;
        if (lastStake || ent.Comp.AllBlessed)
        {
            foreach (var projectile in args.FiredProjectiles)
            {
                if (!TryComp<HeroStakeComponent>(projectile, out var stake))
                    continue;

                stake.Blessed = true;
                if (ent.Comp.BonusBlessedDamage != null)
                    stake.BlessedDamage += ent.Comp.BonusBlessedDamage;
            }
        }

        if (!lastStake)
            return;

        if (!TryComp<HeroStanceComponent>(ent.Comp.Hero, out var stance))
            return;

        var stowTime = _timing.CurTime + ent.Comp.StowDelay;
        if (stowTime < stance.EndTime)
            stance.EndTime = stowTime;
    }

    private void OnStakeHit(Entity<HeroStakeComponent> ent, ref ProjectileHitEvent args)
    {
        // This event comes before the stake's own damage, which has to count towards the execute threshold.
        if (ent.Comp.Blessed && args.Shooter is { } hero)
            _blessedHits.Add((args.Target, hero, ent.Comp));
    }

    private void OnMobStateChanged(Entity<HeroStanceComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            RemCompDeferred<HeroStanceComponent>(ent);
    }

    private void OnShutdown(Entity<HeroStanceComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent.Comp.Launcher))
            QueueDel(ent.Comp.Launcher);

        if (!TerminatingOrDeleted(ent))
            RemComp<HeroSpeedBoostComponent>(ent);

        if (!TerminatingOrDeleted(ent) && ent.Comp.PreviousHand is { } hand)
            _hands.TrySetActiveHand(ent.Owner, hand);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var (target, hero, stake) in _blessedHits)
        {
            if (!TerminatingOrDeleted(target) && _combat.IsEnemy(hero, target))
                _combat.DealBlessedDamage(target, stake.BlessedDamage, stake.ExecuteThreshold, hero);
        }

        _blessedHits.Clear();

        var query = EntityQueryEnumerator<HeroStanceComponent>();
        while (query.MoveNext(out var uid, out var stance))
        {
            if (stance.EndTime <= _timing.CurTime)
                RemCompDeferred<HeroStanceComponent>(uid);
        }
    }
}
