using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Timing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroKillSystem : EntitySystem
{
    // Kills from bleeding or burning after the last hit still count, like in Deadlock.
    private static readonly TimeSpan CreditWindow = TimeSpan.FromSeconds(10);

    [Dependency] private readonly HeroSystem _hero = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    // Bodies with a nervous system raise the death event twice.
    private readonly HashSet<EntityUid> _handledDeaths = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MeleeHitEvent>(OnMeleeHit);
    }

    public void MarkHit(EntityUid hero, EntityUid target)
    {
        if (hero == target || !HasComp<HeroUpgradesComponent>(hero) || TerminatingOrDeleted(target))
            return;

        var attacker = EnsureComp<HeroLastAttackerComponent>(target);
        attacker.Hero = hero;
        attacker.HitTime = _timing.CurTime;
    }

    private void OnMeleeHit(MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        foreach (var target in args.HitEntities)
        {
            MarkHit(args.User, target);
        }
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || !_handledDeaths.Add(args.Target))
            return;

        var victim = args.Target;
        EntityUid? killer = null;
        if (TryComp<HeroLastAttackerComponent>(victim, out var attacker))
        {
            if (_timing.CurTime - attacker.HitTime <= CreditWindow)
                killer = attacker.Hero;

            RemComp<HeroLastAttackerComponent>(victim);
        }

        killer ??= args.Origin;
        if (killer is not { } hero ||
            TerminatingOrDeleted(hero) ||
            !TryComp<HeroUpgradesComponent>(hero, out var upgrades) ||
            !CountsAsKill(hero, victim))
            return;

        upgrades.Kills++;
        upgrades.Points++;
        Dirty(hero, upgrades);
        _popup.PopupEntity(Loc.GetString("hero-upgrade-point-gained", ("points", upgrades.Points)), hero, hero, PopupType.Medium);
    }

    private bool CountsAsKill(EntityUid hero, EntityUid victim)
    {
        return hero != victim &&
            (HasComp<HumanoidAppearanceComponent>(victim) || HasComp<HeroComponent>(victim)) &&
            !_hero.IsAlly(hero, victim);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _handledDeaths.Clear();
    }
}
