using Content.Client.UserInterface.Controls;
using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Upgrades;
using Content.Shared.Actions.Components;
using Robust.Shared.Prototypes;

namespace Content.Pirate.Client.Heroes;

public sealed class HeroUpgradeMenuSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;

    private SimpleRadialMenu? _menu;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<HeroOpenUpgradeMenuEvent>(OnOpen);
    }

    public override void Shutdown()
    {
        _menu?.Close();
        base.Shutdown();
    }

    private void OnOpen(HeroOpenUpgradeMenuEvent args)
    {
        if (!TryGetEntity(args.Hero, out var hero) || !TryComp<HeroUpgradesComponent>(hero, out var upgrades))
            return;

        _menu?.Close();
        _menu = new SimpleRadialMenu();
        _menu.SetButtons(CreateButtons(upgrades));
        _menu.OnClose += () => _menu = null;
        _menu.OpenCentered();
    }

    private List<RadialMenuOptionBase> CreateButtons(HeroUpgradesComponent upgrades)
    {
        var buttons = new List<RadialMenuOptionBase>();
        for (var i = 0; i < upgrades.Abilities.Count; i++)
        {
            var ability = upgrades.Abilities[i];
            if (!_proto.TryIndex(ability.Action, out var actionProto))
                continue;

            actionProto.TryGetComponent<ActionComponent>(out var action, EntityManager.ComponentFactory);
            var tier = HeroSystem.GetTier(upgrades, i);
            var status = tier < ability.Tiers.Count
                ? Loc.GetString("hero-upgrade-next",
                    ("tier", tier + 1),
                    ("cost", ability.Tiers[tier].Cost),
                    ("description", Loc.GetString(ability.Tiers[tier].Description)))
                : Loc.GetString("hero-upgrade-maxed");

            buttons.Add(new RadialMenuActionOption<int>(OnChosen, i)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(action?.Icon),
                ToolTip = Loc.GetString("hero-upgrade-tooltip",
                    ("ability", actionProto.Name),
                    ("status", status),
                    ("points", upgrades.Points)),
            });
        }

        return buttons;
    }

    private void OnChosen(int ability)
    {
        RaiseNetworkEvent(new HeroBuyUpgradeEvent(ability));
    }
}
