using Robust.Client.Graphics;

namespace Content.Pirate.Client.Heroes;

public sealed class HeroRevealSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new HeroRevealOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<HeroRevealOverlay>();
    }
}
