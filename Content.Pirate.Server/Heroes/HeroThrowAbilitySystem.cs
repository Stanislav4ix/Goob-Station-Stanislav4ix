using System.Numerics;
using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Abilities;
using Content.Shared.Popups;
using Content.Shared.Throwing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroThrowAbilitySystem : EntitySystem
{
    [Dependency] private readonly HeroCombatSystem _combat = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly ThrowingSystem _throwing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroComponent, HeroThrowActionEvent>(OnThrow);
    }

    private void OnThrow(Entity<HeroComponent> ent, ref HeroThrowActionEvent args)
    {
        if (args.Handled)
            return;

        if (args.BlockedByStance && HasComp<HeroStanceComponent>(ent))
        {
            _popup.PopupEntity(Loc.GetString("hero-ability-blocked-by-stance"), ent, ent);
            return;
        }

        if (!_combat.TryGetAim(ent, args.Target, out var origin, out var aim))
            return;

        args.Handled = true;

        if (aim.Length() > args.MaxDistance)
            aim = Vector2.Normalize(aim) * args.MaxDistance;

        var summon = Spawn(args.Proto, origin);
        EnsureComp<HeroSummonComponent>(summon).Hero = ent;
        var summoned = new HeroSummonedEvent(ent, args.Action);
        RaiseLocalEvent(summon, ref summoned);
        _throwing.TryThrow(summon,
            aim,
            args.Speed,
            ent,
            pushbackRatio: 0f,
            compensateFriction: true,
            recoil: false,
            playSound: false,
            predicted: false);
    }
}
