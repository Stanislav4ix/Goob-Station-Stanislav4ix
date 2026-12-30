using System.Numerics;
using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Effects;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Projectiles;
using Robust.Shared.Map;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroCombatSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly HeroKillSystem _kills = default!;
    [Dependency] private readonly HeroSystem _hero = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly MobThresholdSystem _threshold = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroProjectileComponent, ProjectileHitEvent>(OnProjectileHit);
    }

    private void OnProjectileHit(Entity<HeroProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        if (args.Shooter is not { } hero)
            return;

        _kills.MarkHit(hero, args.Target);
        args.Damage = ApplyRevealedBonus(hero, args.Target, args.Damage);
    }

    public DamageSpecifier ApplyRevealedBonus(EntityUid hero, EntityUid target, DamageSpecifier damage)
    {
        if (!TryComp<HeroRevealedComponent>(target, out var revealed) ||
            revealed.DamageMultiplier == 1f ||
            revealed.Revealer != GetNetEntity(hero))
            return damage;

        return damage * revealed.DamageMultiplier;
    }

    public bool IsEnemy(EntityUid hero, EntityUid target)
    {
        return TryComp<MobStateComponent>(target, out var mobState) &&
            !_mobState.IsDead(target, mobState) &&
            !_hero.IsAlly(hero, target);
    }

    /// <summary>
    /// Living enemies of the hero around a point that are not behind a wall.
    /// </summary>
    public List<EntityUid> GetEnemiesInRange(EntityUid hero, MapCoordinates origin, float range)
    {
        var enemies = new List<EntityUid>();
        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(origin, range, LookupFlags.Uncontained))
        {
            // Range 0 only checks for obstructions, the lookup has already checked the distance.
            if (IsEnemy(hero, target) && _interaction.InRangeUnobstructed(origin, target.Owner, 0f))
                enemies.Add(target);
        }

        return enemies;
    }

    /// <summary>
    /// Gets the vector from the hero to the clicked point, or where they are facing if they clicked themselves.
    /// </summary>
    public bool TryGetAim(EntityUid hero, EntityCoordinates target, out MapCoordinates origin, out Vector2 aim)
    {
        origin = _transform.GetMapCoordinates(hero);
        aim = Vector2.Zero;

        var targetMap = _transform.ToMapCoordinates(target);
        if (targetMap.MapId != origin.MapId)
            return false;

        aim = targetMap.Position - origin.Position;
        if (aim.LengthSquared() < 0.01f)
            aim = _transform.GetWorldRotation(hero).ToWorldVec();

        return true;
    }

    /// <returns>False if the target took no damage.</returns>
    public bool DealDamage(EntityUid target, DamageSpecifier damage, EntityUid? hero, bool ignoreResistances = false)
    {
        if (TerminatingOrDeleted(hero))
            hero = null;

        if (hero != null)
        {
            _kills.MarkHit(hero.Value, target);
            damage = ApplyRevealedBonus(hero.Value, target, damage);
        }

        return _damageable.TryChangeDamage(target,
            damage,
            ignoreResistances,
            origin: hero,
            targetPart: TargetBodyPart.Chest,
            canMiss: false);
    }

    /// <summary>
    /// Deals damage that ignores resistances, then kills the target if its remaining health is below the threshold.
    /// </summary>
    public void DealBlessedDamage(EntityUid target, DamageSpecifier damage, float executeThreshold, EntityUid? hero)
    {
        // Also keeps invulnerable targets from being executed.
        if (!DealDamage(target, damage, hero, true))
            return;

        if (TerminatingOrDeleted(target) ||
            _mobState.IsDead(target) ||
            !TryComp<DamageableComponent>(target, out var damageable) ||
            !_threshold.TryGetDeadThreshold(target, out var deadThreshold))
            return;

        var executeDamage = deadThreshold.Value * executeThreshold;
        if (deadThreshold.Value - _threshold.CheckVitalDamage(target, damageable) > executeDamage)
            return;

        DealDamage(target, damage * (executeDamage / damage.GetTotal()), hero, true);

        // Bodies with limbs die from lost consciousness, so reaching the damage threshold may not be enough.
        if (!TerminatingOrDeleted(target) && !_mobState.IsDead(target))
            _mobState.ChangeMobState(target, MobState.Dead, origin: TerminatingOrDeleted(hero) ? null : hero);
    }
}
