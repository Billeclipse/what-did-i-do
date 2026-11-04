using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Collision rules between actors: every actor is a circle (player: <c>player.radius</c>, NPCs: <c>collision.npcRadius</c>)
/// and bodies never overlap. A move is only refused if it would bring two bodies closer while overlapping, so actors that
/// somehow start overlapped can always separate. Tile occupancy (an NPC's current tile) is the grid side of the same rule.
/// </summary>
public static class Bodies
{
    private const float Epsilon = 1e-4f;

    public static float RadiusOf(WorldContext ctx, string actorId) =>
        actorId == ActorIds.Player ? ctx.Balance.Player.Radius : ctx.Balance.Collision.NpcRadius;

    /// <summary>True if moving <paramref name="selfId"/> from <paramref name="from"/> to <paramref name="to"/> pushes into another body.</summary>
    public static bool WouldCollide(WorldContext ctx, string selfId, Vec2 from, Vec2 to) => BlockerOf(ctx, selfId, from, to) is not null;

    /// <summary>Id of the actor the move would push into (the player first), or null if the move is free.</summary>
    public static string? BlockerOf(WorldContext ctx, string selfId, Vec2 from, Vec2 to)
    {
        var radius = RadiusOf(ctx, selfId);
        if (selfId != ActorIds.Player && Blocks(from, to, radius, ctx.State.Player.Position, ctx.Balance.Player.Radius)) return ActorIds.Player;
        var npcRadius = ctx.Balance.Collision.NpcRadius;
        foreach (var other in ctx.State.Npcs)
            if (other.Id != selfId && Blocks(from, to, radius, other.Position, npcRadius)) return other.Id;
        return null;
    }

    /// <summary>True if a body of <paramref name="radius"/> at <paramref name="position"/> overlaps any actor except <paramref name="exceptId"/>.</summary>
    public static bool Overlaps(WorldContext ctx, Vec2 position, float radius, string? exceptId = null)
    {
        if (exceptId != ActorIds.Player && Vec2.Distance(position, ctx.State.Player.Position) < radius + ctx.Balance.Player.Radius - Epsilon)
            return true;
        var npcRadius = ctx.Balance.Collision.NpcRadius;
        foreach (var npc in ctx.State.Npcs)
            if (npc.Id != exceptId && Vec2.Distance(position, npc.Position) < radius + npcRadius - Epsilon) return true;
        return false;
    }

    /// <summary>Id of an NPC (other than <paramref name="exceptId"/>) standing in <paramref name="tile"/>, or null.</summary>
    public static NpcState? NpcInTile(WorldContext ctx, GridPos tile, string? exceptId = null)
    {
        foreach (var npc in ctx.State.Npcs)
            if (npc.Id != exceptId && GridPos.FromWorld(npc.Position) == tile) return npc;
        return null;
    }

    /// <summary>
    /// The walkable tile nearest to <paramref name="start"/> (rings of growing radius, deterministic order) whose centre
    /// is free of bodies, or <paramref name="start"/> itself if nothing better exists.
    /// </summary>
    public static Vec2 FreeSpotNear(WorldContext ctx, Vec2 start, float radius, string selfId)
    {
        if (!Overlaps(ctx, start, radius, selfId)) return start;
        var origin = GridPos.FromWorld(start);
        for (var ring = 1; ring <= 6; ring++)
        for (var dy = -ring; dy <= ring; dy++)
        for (var dx = -ring; dx <= ring; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
            var tile = new GridPos(origin.X + dx, origin.Y + dy);
            if (!ctx.Map.IsWalkable(tile) || Overlaps(ctx, tile.Center, radius, selfId)) continue;
            return tile.Center;
        }

        return start;
    }

    private static bool Blocks(Vec2 from, Vec2 to, float radius, Vec2 other, float otherRadius)
    {
        var min = radius + otherRadius;
        var after = Vec2.Distance(to, other);
        return after < min - Epsilon && after < Vec2.Distance(from, other) - 1e-6f;
    }
}
