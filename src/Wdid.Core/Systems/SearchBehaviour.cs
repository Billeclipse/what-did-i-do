using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Searching: walk to where the player was last seen, then check nearby hiding spots one by one (each kept with a chance
/// based on alertness; the spot that contains the last known position comes first). Every approach uses
/// <see cref="NpcNavigator.SetApproachPath"/>, and "arrived" means within inspect range or bumping into the hidden player,
/// so a searcher can never get stuck pushing against someone. Finding the player forces them out and turns the NPC hostile.
/// </summary>
public static class SearchBehaviour
{
    private const float LookAroundDegreesPerSecond = 90f;

    public static void Update(WorldContext ctx, NpcState npc)
    {
        var speed = ctx.Balance.Npc.SearchSpeed;
        var inspectRange = ctx.Balance.Collision.InspectRange;
        if (!npc.SearchPrepared)
        {
            var target = npc.LastKnownPlayerPosition ?? npc.Position;
            if (!Arrived(ctx, npc, target, inspectRange))
            {
                if (npc.PathGoal is null) NpcNavigator.SetApproachPath(ctx, npc, target, inspectRange, allowRestricted: true);
                if (npc.HasPath)
                {
                    npc.Speed = speed;
                    return;
                }
            }

            NpcBehaviourSystem.StopMoving(npc);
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
            NpcNavigator.SetApproachPath(ctx, npc, SpotCenter(ctx, npc.InspectingSpotId), inspectRange, allowRestricted: true);
            npc.Speed = speed;
            return;
        }

        // Nothing left to check: stand and look around until suspicion fades (→ Calming).
        npc.Speed = 0;
        npc.Facing = Vec2.FromAngle(npc.Facing.Angle + (LookAroundDegreesPerSecond * MathF.PI / 180f * ctx.Dt));
    }

    /// <summary>Close enough to look: within range, or blocked by the (hidden) player who is right there.</summary>
    private static bool Arrived(WorldContext ctx, NpcState npc, Vec2 target, float range) =>
        Vec2.Distance(npc.Position, target) <= range ||
        (npc.BlockedBy == ActorIds.Player && ctx.State.Player.Hidden && Vec2.Distance(ctx.State.Player.Position, target) <= range);

    private static Vec2 SpotCenter(WorldContext ctx, string spotId)
    {
        var spot = ctx.Lookup.HidingSpots[spotId];
        return new GridPos(spot.X, spot.Y).Center;
    }

    private static void PrepareSearch(WorldContext ctx, NpcState npc, Vec2 around)
    {
        var cfg = ctx.Balance.States;
        var alertness = ctx.Lookup.Npcs[npc.Id].Alertness;
        var aroundTile = GridPos.FromWorld(around);
        npc.SearchQueue = ctx.Config.Level.HidingSpots
            .Select(s => (Spot: s, Distance: Vec2.Distance(new GridPos(s.X, s.Y).Center, around)))
            .Where(x => x.Distance <= cfg.SearchRadius)
            .OrderBy(x => new GridPos(x.Spot.X, x.Spot.Y) == aroundTile ? 0 : 1) // the spot they saw you near comes first
            .ThenBy(x => x.Distance)
            .Select(x => x.Spot.Id)
            .Where(_ => ctx.Random.Chance(alertness * cfg.SearchCheckChance))
            .ToList();
        npc.SearchPrepared = true;
    }

    private static void Inspect(WorldContext ctx, NpcState npc, string spotId, float speed)
    {
        var spotCenter = SpotCenter(ctx, spotId);
        if (!Arrived(ctx, npc, spotCenter, ctx.Balance.Collision.InspectRange))
        {
            if (npc.HasPath)
            {
                npc.Speed = speed;
                return;
            }

            npc.InspectingSpotId = null; // cannot get close: move on to the next spot
            return;
        }

        NpcBehaviourSystem.StopMoving(npc);
        var look = (spotCenter - npc.Position).Normalized();
        if (!look.IsZero) npc.Facing = look;
        npc.InspectRemaining -= ctx.Dt;
        if (npc.InspectRemaining > 0) return;
        npc.InspectingSpotId = null;
        Find(ctx, npc, spotId);
    }

    /// <summary>Looks into the spot: a player hiding there is pulled out and the finder turns hostile. Returns whether it did.</summary>
    public static bool Find(WorldContext ctx, NpcState npc, string spotId)
    {
        var player = ctx.State.Player;
        if (!player.Hidden || player.HidingSpotId != spotId) return false;

        HidingSystem.ForceOut(ctx, spotId);
        npc.Suspicion = MathF.Max(npc.Suspicion, ctx.Balance.States.HostileEnter);
        npc.LastKnownPlayerPosition = player.Position;
        npc.SeesPlayer = true;
        npc.UnseenSeconds = 0;
        NpcBehaviourSystem.ChangeMood(ctx, npc, NpcMood.Hostile);
        ctx.Events.Publish(new PlayerSpotted(ctx.Tick, npc.Id));
        return true;
    }
}
