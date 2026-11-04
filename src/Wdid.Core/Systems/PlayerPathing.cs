using Wdid.Core.Geometry;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Plans the player's autopilot routes. Hostile Projections block paths (you do not plan a route through a mob) - unless
/// that leaves no route at all: then a hostile NPC standing in open floor (not a 1-tile chokepoint) is planned past, since
/// body steering slides round it as walking by hand would, and a chaser stalled in the way can never strand the auto-walk.
/// Staff-only zones are only entered when the trip starts or ends there; after being stuck behind anyone, the detour also
/// avoids every occupied tile and every tile an NPC is stepping into.
/// </summary>
public static class PlayerPathing
{
    public static List<GridPos>? Plan(WorldContext ctx, GridPos goal, bool avoidEveryone) =>
        Plan(ctx, goal, avoidEveryone, passOpenHostiles: false) ??
        (avoidEveryone ? null : Plan(ctx, goal, avoidEveryone: false, passOpenHostiles: true));

    private static List<GridPos>? Plan(WorldContext ctx, GridPos goal, bool avoidEveryone, bool passOpenHostiles)
    {
        var start = GridPos.FromWorld(ctx.State.Player.Position);
        var heading = new HashSet<GridPos>();
        if (avoidEveryone)
            foreach (var n in ctx.State.Npcs)
                if (n.HasPath) heading.Add(n.Path[n.PathIndex]);

        // Auto-walk never cuts through staff-only areas on the way somewhere else (that would be strange for the
        // player without them choosing it); it does enter them when the start or the goal is inside one.
        bool Restricted(GridPos t) => ctx.Map.ZoneHasTag(ctx.Map.TileAt(t).ZoneId, Simulation.WellKnownTags.Restricted);
        var mayUseRestricted = Restricted(start) || Restricted(goal);

        bool Passable(GridPos tile)
        {
            if (!ctx.Map.IsWalkable(tile)) return false;
            if (tile == goal) return true;
            if (!mayUseRestricted && Restricted(tile)) return false;
            if (heading.Contains(tile)) return false;
            var npc = Bodies.NpcInTile(ctx, tile);
            if (npc is null) return true;
            if (avoidEveryone) return false;
            return npc.Mood != NpcMood.Hostile || (passOpenHostiles && !NpcBehaviourSystem.IsChokepoint(ctx, tile));
        }

        return ctx.Paths.FindPath(start, goal, Passable)?.ToList();
    }
}
