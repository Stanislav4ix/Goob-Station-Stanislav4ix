using System.Linq;
using System.Numerics;
using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Abilities;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Shared.Damage;
using Content.Shared.Physics;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroBlastAbilitySystem : EntitySystem
{
    // HighImpassable covers closed airlocks, which are not Impassable.
    private const CollisionGroup WallMask = CollisionGroup.Impassable | CollisionGroup.HighImpassable;

    [Dependency] private readonly HeroCombatSystem _combat = default!;
    [Dependency] private readonly HeroSystem _hero = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly ThrowingSystem _throwing = default!;

    private readonly List<Entity<HeroWallSlamComponent>> _dueSlams = new();
    private readonly List<(EntityUid Hero, EntityUid Target, DamageSpecifier Damage, float Threshold)> _blessedHits = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroComponent, HeroBlastActionEvent>(OnBlast);
        SubscribeLocalEvent<MeleeHitEvent>(OnMeleeHit);
    }

    private void OnBlast(Entity<HeroComponent> ent, ref HeroBlastActionEvent args)
    {
        if (args.Handled || !_combat.TryGetAim(ent, args.Target, out var origin, out var aim))
            return;

        args.Handled = true;

        var damage = args.Damage;
        var stun = args.WallStun;
        HeroBlastUpgrade? blessed = null;
        foreach (var upgrade in _hero.GetUpgradeEffects<HeroBlastUpgrade>(ent, args.Action))
        {
            if (upgrade.Damage != null)
                damage += upgrade.Damage;

            stun += upgrade.WallStun;
            if (upgrade.BlessedMeleeDamage != null)
                blessed = upgrade;
        }

        var facing = Vector2.Normalize(aim);
        var minDot = MathF.Cos((float) args.Arc.Theta / 2f);

        foreach (var target in _combat.GetEnemiesInRange(ent, origin, args.Range))
        {
            var offset = _transform.GetWorldPosition(target) - origin.Position;
            var direction = offset.LengthSquared() < 0.01f ? facing : Vector2.Normalize(offset);
            if (Vector2.Dot(facing, direction) < minDot)
                continue;

            _combat.DealDamage(target, damage, ent);
            if (TerminatingOrDeleted(target) || !TryKnockback(ent, target, direction, args, out var slam))
                continue;

            slam.Comp.Stun = stun;
            slam.Comp.BlessedMeleeDamage = blessed?.BlessedMeleeDamage;
            slam.Comp.BlessedMeleeExecuteThreshold = blessed?.BlessedMeleeExecuteThreshold ?? 0f;
        }
    }

    /// <returns>True if the target will hit a wall.</returns>
    private bool TryKnockback(EntityUid hero,
        EntityUid target,
        Vector2 direction,
        HeroBlastActionEvent args,
        out Entity<HeroWallSlamComponent> slam)
    {
        slam = default;
        var position = _transform.GetMapCoordinates(target);
        var ray = new CollisionRay(position.Position, direction, (int) WallMask);
        var hits = _physics.IntersectRay(position.MapId, ray, args.PushDistance, target, false)
            .Where(hit => hit.HitEntity != hero)
            .ToList();

        _throwing.TryThrow(target,
            direction * args.PushDistance,
            args.PushSpeed,
            hero,
            pushbackRatio: 0f,
            recoil: false,
            playSound: false,
            doSpin: false,
            predicted: false);

        if (hits.Count == 0)
            return false;

        var comp = EnsureComp<HeroWallSlamComponent>(target);
        comp.Hero = hero;
        comp.ImpactAt = _timing.CurTime + TimeSpan.FromSeconds(hits[0].Distance / args.PushSpeed);
        comp.Damage = args.WallDamage;
        comp.Sound = args.WallSound;
        slam = (target, comp);
        return true;
    }

    private void OnMeleeHit(MeleeHitEvent args)
    {
        // Only wide swings have a direction, they are the heavy attacks here.
        if (!args.IsHit || args.Direction == null || !TryComp<HeroBlessedMeleeComponent>(args.User, out var blessed))
            return;

        var hit = false;
        foreach (var target in args.HitEntities)
        {
            if (!_combat.IsEnemy(args.User, target))
                continue;

            _blessedHits.Add((args.User, target, blessed.Damage, blessed.ExecuteThreshold));
            hit = true;
        }

        if (hit)
            RemComp<HeroBlessedMeleeComponent>(args.User);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Applied after the swing's own damage, which counts towards the execute threshold.
        foreach (var (hero, target, damage, threshold) in _blessedHits)
        {
            if (!TerminatingOrDeleted(target) && _combat.IsEnemy(hero, target))
                _combat.DealBlessedDamage(target, damage, threshold, hero);
        }

        _blessedHits.Clear();

        _dueSlams.Clear();
        var query = EntityQueryEnumerator<HeroWallSlamComponent>();
        while (query.MoveNext(out var uid, out var slam))
        {
            if (slam.ImpactAt <= _timing.CurTime)
                _dueSlams.Add((uid, slam));
        }

        foreach (var (uid, slam) in _dueSlams)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            RemComp<HeroWallSlamComponent>(uid);
            if (!_combat.IsEnemy(slam.Hero, uid))
                continue;

            _audio.PlayPvs(slam.Sound, uid);
            _stun.TryUpdateStunDuration(uid, slam.Stun);
            _combat.DealDamage(uid, slam.Damage, slam.Hero);

            if (slam.BlessedMeleeDamage != null && !TerminatingOrDeleted(slam.Hero))
            {
                var blessed = EnsureComp<HeroBlessedMeleeComponent>(slam.Hero);
                blessed.Damage = slam.BlessedMeleeDamage;
                blessed.ExecuteThreshold = slam.BlessedMeleeExecuteThreshold;
            }
        }
    }
}
