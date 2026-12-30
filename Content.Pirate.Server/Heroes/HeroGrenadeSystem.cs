using System.Numerics;
using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Abilities;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Shared._Pirate.StarlightSpecies.Neocyte;
using Content.Shared.Mobs.Systems;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroGrenadeSystem : EntitySystem
{
    [Dependency] private readonly HeroCombatSystem _combat = default!;
    [Dependency] private readonly HeroSystem _hero = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly List<Entity<HeroGrenadeComponent>> _dueGrenades = new();
    private readonly List<Entity<HeroBurningComponent>> _dueBurns = new();
    private readonly HashSet<(EntityUid Hero, EntityUid Target)> _burnedThisTick = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroGrenadeComponent, HeroSummonedEvent>(OnSummoned);
        SubscribeLocalEvent<HeroGrenadeComponent, ThrowDoHitEvent>(OnHit);
        SubscribeLocalEvent<HeroGrenadeComponent, StopThrowEvent>(OnStopThrow);
        SubscribeLocalEvent<HeroBurningComponent, ComponentShutdown>(OnBurnShutdown);
    }

    private void OnSummoned(Entity<HeroGrenadeComponent> ent, ref HeroSummonedEvent args)
    {
        foreach (var upgrade in _hero.GetUpgradeEffects<HeroGrenadeUpgrade>(args.Hero, args.Action))
        {
            ent.Comp.Radius += upgrade.Radius;
            ent.Comp.BurnRadius += upgrade.Radius;
            ent.Comp.BurnDuration += upgrade.BurnDuration;
            ent.Comp.HealingModifier = MathF.Max(0f, ent.Comp.HealingModifier + upgrade.HealingModifier);
        }
    }

    private void OnHit(Entity<HeroGrenadeComponent> ent, ref ThrowDoHitEvent args)
    {
        if (TryComp<HeroSummonComponent>(ent, out var summon) &&
            summon.Hero is { } hero &&
            _combat.IsEnemy(hero, args.Target))
        {
            ent.Comp.DetonateAt = _timing.CurTime;
            return;
        }

        StartFuse(ent);
    }

    private void OnStopThrow(Entity<HeroGrenadeComponent> ent, ref StopThrowEvent args)
    {
        StartFuse(ent);
    }

    private void StartFuse(Entity<HeroGrenadeComponent> ent)
    {
        ent.Comp.DetonateAt ??= _timing.CurTime + ent.Comp.Fuse;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateGrenades();
        UpdateBurns();
    }

    private void UpdateGrenades()
    {
        _dueGrenades.Clear();
        var query = EntityQueryEnumerator<HeroGrenadeComponent>();
        while (query.MoveNext(out var uid, out var grenade))
        {
            if (!grenade.Detonated && grenade.DetonateAt <= _timing.CurTime)
                _dueGrenades.Add((uid, grenade));
        }

        foreach (var grenade in _dueGrenades)
        {
            Detonate(grenade);
        }
    }

    private void Detonate(Entity<HeroGrenadeComponent> ent)
    {
        ent.Comp.Detonated = true;
        QueueDel(ent);

        var coordinates = Transform(ent).Coordinates;
        _audio.PlayPvs(ent.Comp.DetonateSound, coordinates);
        if (ent.Comp.DetonateEffect is { } effect)
            Spawn(effect, coordinates);

        if (!TryComp<HeroSummonComponent>(ent, out var summon) || summon.Hero is not { } hero)
            return;

        foreach (var target in _combat.GetEnemiesInRange(hero, _transform.GetMapCoordinates(ent), ent.Comp.Radius))
        {
            _combat.DealDamage(target, ent.Comp.Damage, hero);
            if (!TerminatingOrDeleted(target) && !_mobState.IsDead(target))
                Ignite(target, hero, ent.Comp);
        }
    }

    private void Ignite(EntityUid target, EntityUid hero, HeroGrenadeComponent grenade)
    {
        var alreadyBurning = HasComp<HeroBurningComponent>(target);
        var burning = EnsureComp<HeroBurningComponent>(target);
        burning.Hero = hero;
        burning.Damage = grenade.BurnDamage;
        burning.Radius = grenade.BurnRadius;
        burning.Interval = grenade.BurnInterval;
        burning.NextTick = _timing.CurTime + grenade.BurnInterval;
        burning.EndTime = _timing.CurTime + grenade.BurnDuration;

        if (alreadyBurning)
            return;

        if (TryComp<UniversalHealModifierComponent>(target, out var healing))
            burning.PreviousHealingModifier = healing.Modifier;
        else
            healing = EnsureComp<UniversalHealModifierComponent>(target);

        healing.Modifier *= grenade.HealingModifier;

        if (grenade.BurnEffect is { } effect)
            burning.Effect = SpawnAttachedTo(effect, new EntityCoordinates(target, Vector2.Zero));
    }

    private void UpdateBurns()
    {
        _dueBurns.Clear();
        var query = EntityQueryEnumerator<HeroBurningComponent>();
        while (query.MoveNext(out var uid, out var burning))
        {
            if (burning.NextTick <= _timing.CurTime)
                _dueBurns.Add((uid, burning));
        }

        // Several enemies lit by the same hero must not multiply the damage to everyone standing between them.
        _burnedThisTick.Clear();
        foreach (var burning in _dueBurns)
        {
            UpdateBurn(burning);
        }
    }

    private void UpdateBurn(Entity<HeroBurningComponent> ent)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (_mobState.IsDead(ent))
        {
            RemComp<HeroBurningComponent>(ent);
            return;
        }

        var hero = ent.Comp.Hero;
        var origin = _transform.GetMapCoordinates(ent);
        foreach (var target in _combat.GetEnemiesInRange(hero, origin, ent.Comp.Radius))
        {
            if (_burnedThisTick.Add((hero, target)))
                _combat.DealDamage(target, ent.Comp.Damage, hero, true);
        }

        ent.Comp.NextTick += ent.Comp.Interval;
        if (ent.Comp.NextTick > ent.Comp.EndTime)
            RemComp<HeroBurningComponent>(ent);
    }

    private void OnBurnShutdown(Entity<HeroBurningComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        QueueDel(ent.Comp.Effect);

        if (ent.Comp.PreviousHealingModifier is not { } previous)
            RemComp<UniversalHealModifierComponent>(ent);
        else if (TryComp<UniversalHealModifierComponent>(ent, out var healing))
            healing.Modifier = previous;
    }
}
