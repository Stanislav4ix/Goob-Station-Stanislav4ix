using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Charges.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroUpgradeSystem : EntitySystem
{
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedChargesSystem _charges = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroUpgradesComponent, HeroOpenUpgradesActionEvent>(OnOpenMenu);
        SubscribeNetworkEvent<HeroBuyUpgradeEvent>(OnBuy);
    }

    private void OnOpenMenu(Entity<HeroUpgradesComponent> ent, ref HeroOpenUpgradesActionEvent args)
    {
        if (args.Handled || !TryComp<ActorComponent>(ent, out var actor))
            return;

        args.Handled = true;
        RaiseNetworkEvent(new HeroOpenUpgradeMenuEvent(GetNetEntity(ent)), actor.PlayerSession);
    }

    private void OnBuy(HeroBuyUpgradeEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } hero ||
            !TryComp<HeroUpgradesComponent>(hero, out var upgrades) ||
            msg.Ability < 0 ||
            msg.Ability >= upgrades.Abilities.Count ||
            _mobState.IsIncapacitated(hero))
            return;

        var ability = upgrades.Abilities[msg.Ability];
        var tier = HeroSystem.GetTier(upgrades, msg.Ability);
        if (tier >= ability.Tiers.Count)
            return;

        var next = ability.Tiers[tier];
        if (upgrades.Points < next.Cost)
        {
            _popup.PopupEntity(Loc.GetString("hero-upgrade-not-enough-points", ("cost", next.Cost)), hero, hero);
            return;
        }

        while (upgrades.Tiers.Count <= msg.Ability)
            upgrades.Tiers.Add(0);

        upgrades.Points -= next.Cost;
        upgrades.Tiers[msg.Ability] = tier + 1;
        Dirty(hero, upgrades);

        if (FindAction(hero, ability.Action) is { } action)
        {
            foreach (var effect in next.Effects)
                ApplyToAction(action, effect);
        }

        _popup.PopupEntity(Loc.GetString("hero-upgrade-bought", ("tier", tier + 1)), hero, hero);
        RaiseNetworkEvent(new HeroOpenUpgradeMenuEvent(GetNetEntity(hero)), args.SenderSession);
    }

    private Entity<ActionComponent>? FindAction(EntityUid hero, string proto)
    {
        foreach (var action in _actions.GetActions(hero))
        {
            if (Prototype(action)?.ID == proto)
                return action;
        }

        return null;
    }

    private void ApplyToAction(Entity<ActionComponent> action, HeroUpgradeEffect effect)
    {
        switch (effect)
        {
            case HeroUseDelayUpgrade delay when action.Comp.UseDelay is { } useDelay:
                var reduced = useDelay - delay.Reduction;
                _actions.SetUseDelay(action.AsNullable(), reduced > TimeSpan.Zero ? reduced : TimeSpan.Zero);
                break;
            case HeroActionComponentsUpgrade components:
                EntityManager.AddComponents(action, components.Components);
                break;
            case HeroChargesUpgrade charges when TryComp<LimitedChargesComponent>(action, out var limited):
                _charges.SetMaxCharges((action.Owner, limited), limited.MaxCharges + charges.Charges);
                _charges.AddCharges(action.Owner, charges.Charges);
                break;
        }
    }
}
