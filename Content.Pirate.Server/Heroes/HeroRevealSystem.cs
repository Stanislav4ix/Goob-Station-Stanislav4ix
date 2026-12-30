using Content.Pirate.Shared.Heroes.Effects;
using Robust.Shared.Timing;

namespace Content.Pirate.Server.Heroes;

public sealed class HeroRevealSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<HeroRevealedComponent>();
        while (query.MoveNext(out var uid, out var revealed))
        {
            if (revealed.EndTime <= _timing.CurTime)
                RemCompDeferred<HeroRevealedComponent>(uid);
        }
    }
}
