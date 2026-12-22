using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Scripting;

/// <summary>
/// "Is anyone about to look here?" for scripts (the <c>unwatched</c> wait): a change of clothes is seen by whoever looks
/// at the spot when it ends, so a careful player watches where people are walking, not only where they look now. Follows
/// each townsperson's planned path at their walking speed; where they turn after it is beyond what a player could read.
/// </summary>
public static class WatchForecast
{
    /// <summary>Seconds between the forecast's samples.</summary>
    private const float Step = 0.25f;

    /// <summary>
    /// True when no townsperson's view covers the player's spot now, nor at any moment of the next
    /// <paramref name="lookAhead"/> seconds as far as their walk can be foreseen.
    /// </summary>
    public static bool Unwatched(World world, float lookAhead)
    {
        var ctx = world.Context;
        var place = world.State.Player.Position;
        foreach (var npc in world.State.Npcs)
        {
            var config = ctx.Lookup.Npcs[npc.Id];
            if (config.Contact) continue;
            if (PerceptionSystem.SightOfPlace(ctx, npc, place) > 0) return false;
            if (lookAhead <= 0 || !npc.HasPath) continue;
            var speed = npc.Speed > 0 ? npc.Speed : config.WalkSpeed;
            for (var t = Step; t <= lookAhead + 1e-4f; t += Step)
            {
                var (position, facing) = AlongPath(npc, speed * t);
                if (PerceptionSystem.VisionStrength(ctx, position, facing, place) > 0) return false;
            }
        }

        return true;
    }

    /// <summary>Where the NPC will be, and which way it will face, after walking <paramref name="distance"/> along its path.</summary>
    private static (Vec2 Position, Vec2 Facing) AlongPath(NpcState npc, float distance)
    {
        var position = npc.Position;
        var facing = npc.Facing;
        for (var i = npc.PathIndex; i < npc.Path.Count; i++)
        {
            var to = npc.Path[i].Center - position;
            var length = to.Length;
            if (length <= 1e-4f) continue;
            facing = to / length;
            if (length >= distance) return (position + (facing * distance), facing);
            position = npc.Path[i].Center;
            distance -= length;
        }

        return (position, facing);
    }
}
