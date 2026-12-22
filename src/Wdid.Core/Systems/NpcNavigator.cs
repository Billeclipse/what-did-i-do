using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>Path requests for Projections (shared by routine, follow, chase and search behaviours).</summary>
public static class NpcNavigator
{
    /// <summary>Path searches tried per approach request before giving up (unreachable pockets are rare).</summary>
    private const int MaxApproachAttempts = 12;

    /// <summary>
    /// Plans a path to <paramref name="goal"/>. Customers avoid restricted zones; staff and chasing NPCs may enter.
    /// An unreachable goal leaves an empty path (the NPC simply stays) rather than throwing. With
    /// <paramref name="avoidOccupied"/> (a detour after being blocked) tiles holding other actors are avoided, except the goal.
    /// </summary>
    public static void SetPath(WorldContext ctx, NpcState npc, GridPos goal, bool allowRestricted, bool avoidOccupied = false)
    {
        var start = GridPos.FromWorld(npc.Position);
        var playerTile = GridPos.FromWorld(ctx.State.Player.Position);
        bool Free(GridPos p) => !avoidOccupied || p == goal || (p != playerTile && Bodies.NpcInTile(ctx, p, npc.Id) is null);
        bool Passable(GridPos p) =>
            ctx.Map.IsWalkable(p) && Free(p) && !TrainTraffic.IsOffLimits(ctx, npc, ctx.Map.TileAt(p)) &&
            (allowRestricted || !ctx.Map.ZoneHasTag(ctx.Map.TileAt(p).ZoneId, WellKnownTags.Restricted) ||
             ctx.Map.ZoneHasTag(ctx.Map.TileAt(start).ZoneId, WellKnownTags.Restricted));
        var path = ctx.Paths.FindPath(start, goal, Passable);
        npc.Path = path?.ToList() ?? new List<GridPos>();
        npc.PathIndex = 0;
        npc.PathGoal = goal;
        npc.DirectTarget = null;
        npc.RepathCooldown = ctx.Balance.Npc.RepathSeconds;
    }

    /// <summary>
    /// The one way pursuers, followers and searchers get close to something: plans a path to the reachable walkable tile
    /// nearest to <paramref name="target"/> (preferring tiles whose centre is within <paramref name="range"/>; ties: nearer to the
    /// NPC, then grid order). Works when the target stands somewhere no NPC can walk (a table, a hiding spot someone is in).
    /// Returns false (and leaves an empty path) if nothing near the target is reachable. <paramref name="exclude"/> skips one
    /// tile (a chaser wedged there looks for another way in).
    /// </summary>
    public static bool SetApproachPath(WorldContext ctx, NpcState npc, Vec2 target, float range, bool allowRestricted,
        GridPos? exclude = null)
    {
        var start = GridPos.FromWorld(npc.Position);
        var center = GridPos.FromWorld(target);
        var reach = (int)MathF.Ceiling(range) + 2;
        var candidates = new List<(GridPos Tile, float ToTarget, float ToNpc)>();
        for (var y = center.Y - reach; y <= center.Y + reach; y++)
        for (var x = center.X - reach; x <= center.X + reach; x++)
        {
            var tile = new GridPos(x, y);
            if (!ctx.Map.IsWalkable(tile) || tile == exclude || TrainTraffic.IsOffLimits(ctx, npc, ctx.Map.TileAt(tile))) continue;
            candidates.Add((tile, Vec2.Distance(tile.Center, target), Vec2.Distance(tile.Center, npc.Position)));
        }

        // Order: tiles within range first (nearest to the NPC = shortest approach), then the rest by closeness to the
        // target; grid order breaks ties so the choice is deterministic.
        candidates.Sort((a, b) =>
        {
            var aIn = a.ToTarget <= range;
            var bIn = b.ToTarget <= range;
            if (aIn != bIn) return aIn ? -1 : 1;
            var primary = aIn ? a.ToNpc.CompareTo(b.ToNpc) : a.ToTarget.CompareTo(b.ToTarget);
            if (primary != 0) return primary;
            var secondary = aIn ? a.ToTarget.CompareTo(b.ToTarget) : a.ToNpc.CompareTo(b.ToNpc);
            if (secondary != 0) return secondary;
            return a.Tile.Y != b.Tile.Y ? a.Tile.Y.CompareTo(b.Tile.Y) : a.Tile.X.CompareTo(b.Tile.X);
        });

        var attempts = 0;
        foreach (var candidate in candidates)
        {
            if (candidate.Tile == start)
            {
                npc.Path = new List<GridPos>();
                npc.PathIndex = 0;
                npc.PathGoal = start;
                npc.DirectTarget = null;
                npc.RepathCooldown = ctx.Balance.Npc.RepathSeconds;
                return true;
            }

            if (++attempts > MaxApproachAttempts) break;
            SetPath(ctx, npc, candidate.Tile, allowRestricted);
            if (npc.HasPath) return true;
        }

        npc.Path = new List<GridPos>();
        npc.PathIndex = 0;
        npc.PathGoal = null;
        return false;
    }

    /// <summary>
    /// Tries a path around occupied tiles; keeps the current path (and returns false) if there is none, so a blocked
    /// NPC never mistakes "no detour" for "arrived".
    /// </summary>
    public static bool TryDetour(WorldContext ctx, NpcState npc, GridPos goal, bool allowRestricted)
    {
        var oldPath = npc.Path;
        var oldIndex = npc.PathIndex;
        SetPath(ctx, npc, goal, allowRestricted, avoidOccupied: true);
        if (npc.HasPath || GridPos.FromWorld(npc.Position) == goal) return true;
        npc.Path = oldPath;
        npc.PathIndex = oldIndex;
        return false;
    }

    /// <summary>True if the NPC may enter restricted zones on its routine.</summary>
    public static bool IsStaff(WorldContext ctx, NpcState npc) => ctx.Lookup.Npcs[npc.Id].Staff;
}
