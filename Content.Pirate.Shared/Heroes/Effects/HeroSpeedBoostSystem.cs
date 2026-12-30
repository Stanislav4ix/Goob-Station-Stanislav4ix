using Content.Shared.Movement.Systems;

namespace Content.Pirate.Shared.Heroes.Effects;

public sealed class HeroSpeedBoostSystem : EntitySystem
{
    [Dependency] private readonly MovementSpeedModifierSystem _speed = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeroSpeedBoostComponent, ComponentStartup>((uid, _, _) => _speed.RefreshMovementSpeedModifiers(uid));
        SubscribeLocalEvent<HeroSpeedBoostComponent, ComponentShutdown>((uid, _, _) => _speed.RefreshMovementSpeedModifiers(uid));
        SubscribeLocalEvent<HeroSpeedBoostComponent, AfterAutoHandleStateEvent>((uid, _, _) => _speed.RefreshMovementSpeedModifiers(uid));
        SubscribeLocalEvent<HeroSpeedBoostComponent, RefreshMovementSpeedModifiersEvent>(OnRefresh);
    }

    public void SetModifier(EntityUid uid, float modifier)
    {
        var boost = EnsureComp<HeroSpeedBoostComponent>(uid);
        boost.Modifier = modifier;
        Dirty(uid, boost);
        _speed.RefreshMovementSpeedModifiers(uid);
    }

    private void OnRefresh(Entity<HeroSpeedBoostComponent> ent, RefreshMovementSpeedModifiersEvent args)
    {
        // Still raised while the component shuts down.
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.ModifySpeed(ent.Comp.Modifier);
    }
}
