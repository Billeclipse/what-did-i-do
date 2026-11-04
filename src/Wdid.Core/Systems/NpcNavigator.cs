using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>Path requests for Projections (shared by routine, follow, chase and search behaviours).</summary>
public static class NpcNavigator
{
    /// <summary>
    /// Plans a path to <paramref name="goal"/>. Customers avoid restricted zones; staff and chasing NPCs may enter.
    /// An unreachable goal leaves an empty path (the NPC simply stays) rather than throwing.
    /// </summary>
    public static void SetPath(WorldContext ctx, NpcState npc, GridPos goal, bool allowRestricted)
    {
        var start = GridPos.FromWorld(npc.Position);
        bool Passable(GridPos p) =>
            ctx.Map.IsWalkable(p) && (allowRestricted || !ctx.Map.ZoneHasTag(ctx.Map.TileAt(p).ZoneId, WellKnownTags.Restricted) ||
                                      ctx.Map.ZoneHasTag(ctx.Map.TileAt(start).ZoneId, WellKnownTags.Restricted));
        var path = ctx.Paths.FindPath(start, goal, Passable);
        npc.Path = path?.ToList() ?? new List<GridPos>();
        npc.PathIndex = 0;
        npc.PathGoal = goal;
        npc.RepathCooldown = ctx.Balance.Npc.RepathSeconds;
    }

    /// <summary>True if the NPC may enter restricted zones on its routine.</summary>
    public static bool IsStaff(WorldContext ctx, NpcState npc) => ctx.Lookup.Npcs[npc.Id].Staff;
}
