using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>Path requests for Projections (shared by routine, follow, chase and search behaviours).</summary>
public static class NpcNavigator
{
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
            ctx.Map.IsWalkable(p) && Free(p) &&
            (allowRestricted || !ctx.Map.ZoneHasTag(ctx.Map.TileAt(p).ZoneId, WellKnownTags.Restricted) ||
             ctx.Map.ZoneHasTag(ctx.Map.TileAt(start).ZoneId, WellKnownTags.Restricted));
        var path = ctx.Paths.FindPath(start, goal, Passable);
        npc.Path = path?.ToList() ?? new List<GridPos>();
        npc.PathIndex = 0;
        npc.PathGoal = goal;
        npc.RepathCooldown = ctx.Balance.Npc.RepathSeconds;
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
