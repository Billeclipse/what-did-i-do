using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Searching: walk to where the player was last seen, then check nearby hiding spots one by one (each with a
/// chance based on alertness). Finding the player in a spot forces them out and turns the NPC hostile.
/// </summary>
public static class SearchBehaviour
{
    private const float LookAroundDegreesPerSecond = 90f;

    public static void Update(WorldContext ctx, NpcState npc)
    {
        var speed = ctx.Balance.Npc.SearchSpeed;
        if (!npc.SearchPrepared)
        {
            var target = npc.LastKnownPlayerPosition ?? npc.Position;
            var goal = GridPos.FromWorld(target);
            if (npc.PathGoal != goal) NpcNavigator.SetPath(ctx, npc, goal, allowRestricted: true);
            if (npc.HasPath)
            {
                npc.Speed = speed;
                return;
            }

            PrepareSearch(ctx, npc, target);
        }

        if (npc.InspectingSpotId is { } spotId)
        {
            Inspect(ctx, npc, spotId, speed);
            return;
        }

        if (npc.SearchQueue.Count > 0)
        {
            npc.InspectingSpotId = npc.SearchQueue[0];
            npc.SearchQueue.RemoveAt(0);
            npc.InspectRemaining = ctx.Balance.States.InspectSeconds;
            var spot = ctx.Lookup.HidingSpots[npc.InspectingSpotId];
            NpcNavigator.SetPath(ctx, npc, new GridPos(spot.X, spot.Y), allowRestricted: true);
            npc.Speed = speed;
            return;
        }

        // Nothing left to check: stand and look around until suspicion fades (→ Calming).
        npc.Speed = 0;
        npc.Facing = Vec2.FromAngle(npc.Facing.Angle + (LookAroundDegreesPerSecond * MathF.PI / 180f * ctx.Dt));
    }

    private static void PrepareSearch(WorldContext ctx, NpcState npc, Vec2 around)
    {
        var cfg = ctx.Balance.States;
        var alertness = ctx.Lookup.Npcs[npc.Id].Alertness;
        npc.SearchQueue = ctx.Config.Level.HidingSpots
            .Select(s => (Spot: s, Distance: Vec2.Distance(new GridPos(s.X, s.Y).Center, around)))
            .Where(x => x.Distance <= cfg.SearchRadius)
            .OrderBy(x => x.Distance)
            .Select(x => x.Spot.Id)
            .Where(_ => ctx.Random.Chance(alertness * cfg.SearchCheckChance))
            .ToList();
        npc.SearchPrepared = true;
    }

    private static void Inspect(WorldContext ctx, NpcState npc, string spotId, float speed)
    {
        var spot = ctx.Lookup.HidingSpots[spotId];
        var spotCenter = new GridPos(spot.X, spot.Y).Center;
        if (Vec2.Distance(npc.Position, spotCenter) > ctx.Balance.Collision.InspectRange)
        {
            if (npc.HasPath)
            {
                npc.Speed = speed;
                return;
            }

            npc.InspectingSpotId = null; // could not get close (someone in the way): move on to the next spot
            return;
        }

        NpcBehaviourSystem.StopMoving(npc);
        var look = (spotCenter - npc.Position).Normalized();
        if (!look.IsZero) npc.Facing = look;
        npc.InspectRemaining -= ctx.Dt;
        if (npc.InspectRemaining > 0) return;
        npc.InspectingSpotId = null;

        var player = ctx.State.Player;
        if (!player.Hidden || player.HidingSpotId != spotId) return;

        HidingSystem.ForceOut(ctx, spotId);
        npc.Suspicion = MathF.Max(npc.Suspicion, ctx.Balance.States.HostileEnter);
        npc.LastKnownPlayerPosition = player.Position;
        npc.SeesPlayer = true;
        npc.UnseenSeconds = 0;
        NpcBehaviourSystem.ChangeMood(ctx, npc, NpcMood.Hostile);
        ctx.Events.Publish(new PlayerSpotted(ctx.Tick, npc.Id));
    }
}
