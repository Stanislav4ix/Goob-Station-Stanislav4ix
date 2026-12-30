using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Abilities;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Pirate.Shared.Heroes.Effects;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroTrapSystem : EntitySystem
{
    private static readonly EntProtoId RootedEffect = "StatusEffectHeroRooted";

    [Dependency] private readonly HeroCombatSystem _combat = default!;
    [Dependency] private readonly HeroSystem _hero = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MovementModStatusSystem _movementMod = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly List<Entity<HeroTrapComponent>> _dueTraps = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroTrapComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<HeroTrapComponent, HeroSummonedEvent>(OnSummoned);
        SubscribeLocalEvent<HeroTrapComponent, BeforeDamageChangedEvent>(OnBeforeDamage);
    }

    private void OnMapInit(Entity<HeroTrapComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.ArmAt = _timing.CurTime + ent.Comp.ArmDelay;
    }

    private void OnSummoned(Entity<HeroTrapComponent> ent, ref HeroSummonedEvent args)
    {
        foreach (var upgrade in _hero.GetUpgradeEffects<HeroTrapUpgrade>(args.Hero, args.Action))
        {
            ent.Comp.RootDuration += upgrade.RootDuration;
            ent.Comp.RevealedDamageMultiplier *= upgrade.RevealedDamageMultiplier;
        }
    }

    private void OnBeforeDamage(Entity<HeroTrapComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (!ent.Comp.Armed)
            args.Cancelled = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        _dueTraps.Clear();
        var query = EntityQueryEnumerator<HeroTrapComponent>();
        while (query.MoveNext(out var uid, out var trap))
        {
            if (!trap.Sprung && trap.ArmAt <= now && trap.NextCheck <= now)
                _dueTraps.Add((uid, trap));
        }

        foreach (var trap in _dueTraps)
        {
            UpdateTrap(trap);
        }
    }

    private void UpdateTrap(Entity<HeroTrapComponent> ent)
    {
        ent.Comp.NextCheck = _timing.CurTime + ent.Comp.CheckInterval;

        if (!ent.Comp.Armed)
        {
            ent.Comp.Armed = true;
            _appearance.SetData(ent, HeroTrapVisuals.Armed, true);
            _audio.PlayPvs(ent.Comp.ArmSound, ent);
        }

        if (!TryComp<HeroSummonComponent>(ent, out var summon) || summon.Hero is not { } hero)
            return;

        var origin = _transform.GetMapCoordinates(ent);
        if (GetClosestEnemy(hero, origin, ent.Comp.Radius) is { } target)
            Spring(ent, target, hero);
    }

    private EntityUid? GetClosestEnemy(EntityUid hero, MapCoordinates origin, float radius)
    {
        EntityUid? closest = null;
        var closestDistance = float.MaxValue;
        foreach (var enemy in _combat.GetEnemiesInRange(hero, origin, radius))
        {
            var distance = (_transform.GetWorldPosition(enemy) - origin.Position).LengthSquared();
            if (distance >= closestDistance)
                continue;

            closest = enemy;
            closestDistance = distance;
        }

        return closest;
    }

    private void Spring(Entity<HeroTrapComponent> ent, EntityUid target, EntityUid hero)
    {
        ent.Comp.Sprung = true;
        _audio.PlayPvs(ent.Comp.SpringSound, Transform(ent).Coordinates);
        QueueDel(ent);

        _combat.DealDamage(target, ent.Comp.Damage, hero);
        if (TerminatingOrDeleted(target))
            return;

        _movementMod.TryUpdateMovementSpeedModDuration(target, RootedEffect, ent.Comp.RootDuration, 0f);

        if (TerminatingOrDeleted(hero))
            return;

        var revealed = EnsureComp<HeroRevealedComponent>(target);
        revealed.Revealer = GetNetEntity(hero);
        revealed.EndTime = _timing.CurTime + ent.Comp.RevealDuration;
        revealed.DamageMultiplier = ent.Comp.RevealedDamageMultiplier;
        Dirty(target, revealed);
    }
}
