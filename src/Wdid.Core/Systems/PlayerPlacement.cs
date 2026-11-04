using Wdid.Core.Simulation;

namespace Wdid.Core.Systems;

/// <summary>
/// The single rule for where the player may be when not in mid-air: on walkable floor, or standing on furniture/barriers
/// (<c>Elevated</c>). Applied whenever something moves the player outside normal walking — a jump ending or being
/// cancelled, knock-back ending, respawn, entering or leaving a hiding spot — so the player can never end up stuck
/// inside a tile they cannot walk out of.
/// </summary>
public static class PlayerPlacement
{
    public static void Settle(WorldContext ctx)
    {
        var p = ctx.State.Player;
        if (p.IsJumping) return;
        var mover = new BodyMover(ctx.Map);
        var radius = ctx.Balance.Player.Radius;
        if (!mover.Overlaps(p.Position, radius, t => !t.Walkable))
        {
            p.Elevated = false; // plain floor
            return;
        }

        if (!mover.Overlaps(p.Position, radius, t => !t.Walkable && !t.Jumpable))
        {
            p.Elevated = true; // on a table, bench or barrier: allowed, and they can walk or jump off
            return;
        }

        // Inside something solid (wall, water): move to the nearest free floor.
        p.Position = Bodies.FreeSpotNear(ctx, p.Position, radius, ActorIds.Player);
        p.Elevated = false;
    }
}
