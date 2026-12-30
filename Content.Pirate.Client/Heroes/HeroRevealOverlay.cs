using System.Numerics;
using Content.Pirate.Shared.Heroes;
using Content.Pirate.Shared.Heroes.Effects;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;

namespace Content.Pirate.Client.Heroes;

public sealed class HeroRevealOverlay : Overlay
{
    private static readonly Color RevealColor = Color.FromHex("#ff5a3c");

    [Dependency] private readonly IEntityManager _entity = default!;
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IPlayerManager _player = default!;

    private readonly HeroSystem _hero;
    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;

    // Drawn after the field of view, so the sprites show through walls.
    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public HeroRevealOverlay()
    {
        IoCManager.InjectDependencies(this);

        _hero = _entity.System<HeroSystem>();
        _sprite = _entity.System<SpriteSystem>();
        _transform = _entity.System<TransformSystem>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return args.Viewport.Eye == _eye.CurrentEye && _entity.HasComponent<HeroComponent>(_player.LocalEntity);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } player || args.Viewport.Eye is not { } eye)
            return;

        var handle = args.WorldHandle;
        var query = _entity.EntityQueryEnumerator<HeroRevealedComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var revealed, out var sprite, out var xform))
        {
            if (xform.MapID != args.MapId ||
                !sprite.Visible ||
                !_entity.TryGetEntity(revealed.Revealer, out var revealer) ||
                !_hero.IsAlly(revealer.Value, player))
                continue;

            var (position, rotation) = _transform.GetWorldPositionRotation(xform);
            var originalColor = sprite.Color;
            _sprite.SetColor((uid, sprite), RevealColor);
            _sprite.RenderSprite((uid, sprite), handle, eye.Rotation, rotation, position);
            _sprite.SetColor((uid, sprite), originalColor);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }
}
