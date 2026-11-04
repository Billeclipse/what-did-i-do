using Wdid.Core.Geometry;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Plans the player's autopilot routes. Hostile Projections always block paths (you cannot plan a route through a
/// mob), staff-only zones are only entered when the trip starts or ends there; after being stuck behind anyone, the detour also avoids every occupied tile and every tile an NPC is stepping into.
/// </summary>
public static class PlayerPathing
{
    public static List<GridPos>? Plan(WorldContext ctx, GridPos goal, bool avoidEveryone)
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
            return npc is null || (!avoidEveryone && npc.Mood != NpcMood.Hostile);
        }

        return ctx.Paths.FindPath(start, goal, Passable)?.ToList();
    }
}
