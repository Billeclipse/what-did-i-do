using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Runs the Projection state machine and the behaviour of each state: routine (Friendly/Calming), stare (Uneasy),
/// follow at a distance (Suspicious), chase and push (Hostile), and search hiding spots (Searching).
/// Also tracks hostile episodes of the dream as a whole.
/// </summary>
public sealed class NpcBehaviourSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        foreach (var npc in ctx.State.Npcs)
        {
            var config = ctx.Lookup.Npcs[npc.Id];
            if (config.Contact)
            {
                RoutineBehaviour.Update(ctx, npc);
                continue;
            }

            npc.MoodSeconds += ctx.Dt;
            npc.AttackCooldown = MathF.Max(0, npc.AttackCooldown - ctx.Dt);
            var next = NpcStateMachine.Next(npc.Mood, npc.Suspicion, npc.MoodSeconds, npc.SeesPlayer, npc.UnseenSeconds, ctx.Balance.States);
            if (next != npc.Mood) ChangeMood(ctx, npc, next);
            Behave(ctx, npc);
        }

        TrackDreamHostility(ctx);
    }

    /// <summary>Switches mood, publishes the event and resets per-state data.</summary>
    public static void ChangeMood(WorldContext ctx, NpcState npc, NpcMood next)
    {
        var from = npc.Mood;
        npc.Mood = next;
        npc.MoodSeconds = 0;
        switch (next)
        {
            case NpcMood.Friendly or NpcMood.Calming:
                if (from is not (NpcMood.Friendly or NpcMood.Calming)) RoutineBehaviour.Resume(npc);
                break;
            case NpcMood.Searching:
                npc.SearchPrepared = false;
                npc.SearchQueue.Clear();
                npc.InspectingSpotId = null;
                StopMoving(npc);
                break;
            default:
                npc.Waiting = false;
                StopMoving(npc);
                break;
        }

        ctx.Events.Publish(new NpcStateChanged(ctx.Tick, npc.Id, from, next));
    }

    private static void Behave(WorldContext ctx, NpcState npc)
    {
        switch (npc.Mood)
        {
            case NpcMood.Friendly:
            case NpcMood.Calming:
                RoutineBehaviour.Update(ctx, npc);
                break;
            case NpcMood.Uneasy:
                npc.Activity = "uneasy";
                npc.Speed = 0;
                FaceTarget(ctx, npc);
                break;
            case NpcMood.Suspicious:
                npc.Activity = "following";
                Follow(ctx, npc, ctx.Balance.States.FollowDistance, ctx.Balance.Npc.FollowSpeed);
                break;
            case NpcMood.Hostile:
                npc.Activity = "chasing";
                Follow(ctx, npc, 0, ctx.Balance.Npc.ChaseSpeed);
                TryAttack(ctx, npc);
                break;
            case NpcMood.Searching:
                npc.Activity = "searching";
                SearchBehaviour.Update(ctx, npc);
                break;
        }
    }

    private static Vec2? Target(WorldContext ctx, NpcState npc) =>
        npc.SeesPlayer ? ctx.State.Player.Position : npc.LastKnownPlayerPosition;

    private static void FaceTarget(WorldContext ctx, NpcState npc)
    {
        if (Target(ctx, npc) is not { } target) return;
        var dir = (target - npc.Position).Normalized();
        if (!dir.IsZero) npc.Facing = dir;
    }

    private static void Follow(WorldContext ctx, NpcState npc, float keepDistance, float speed)
    {
        if (Target(ctx, npc) is not { } target)
        {
            npc.Speed = 0;
            return;
        }

        var distance = Vec2.Distance(npc.Position, target);
        if (distance <= keepDistance)
        {
            StopMoving(npc);
            FaceTarget(ctx, npc);
            return;
        }

        npc.RepathCooldown -= ctx.Dt;
        var goal = GridPos.FromWorld(target);
        if (npc.PathGoal != goal && (npc.RepathCooldown <= 0 || !npc.HasPath))
            NpcNavigator.SetPath(ctx, npc, goal, allowRestricted: true);

        if (!npc.HasPath && GridPos.FromWorld(npc.Position) == goal)
        {
            // Same tile as the target: step to its centre (close enough to touch anyone in the tile).
            npc.Path = new List<GridPos> { goal };
            npc.PathIndex = 0;
        }

        npc.Speed = speed;
    }

    private static void TryAttack(WorldContext ctx, NpcState npc)
    {
        var player = ctx.State.Player;
        var cfg = ctx.Balance.States;
        if (player.Hidden || npc.AttackCooldown > 0) return;
        var offset = player.Position - npc.Position;
        if (offset.Length > cfg.AttackRange) return;

        var dir = offset.Normalized();
        if (dir.IsZero) dir = npc.Facing.Normalized();
        player.KnockbackVelocity = dir * ctx.Balance.Player.KnockbackSpeed;
        player.KnockbackRemaining = ctx.Balance.Player.KnockbackSeconds;
        player.AutoPath = null;
        player.JumpRemaining = 0;
        npc.AttackCooldown = cfg.AttackCooldownSeconds;
        ctx.State.Dream.AttackPressure += ctx.Balance.Tension.AttackPressure;
        ctx.Events.Publish(new PlayerAttacked(ctx.Tick, npc.Id, player.KnockbackVelocity));
    }

    private static void TrackDreamHostility(WorldContext ctx)
    {
        // An episode starts when someone turns hostile and lasts while anyone is still hostile or searching,
        // so a chaser re-spotting the player does not count as a new episode.
        var dream = ctx.State.Dream;
        var anyHostile = ctx.State.Npcs.Any(n => n.Mood == NpcMood.Hostile);
        var anyHunting = anyHostile || ctx.State.Npcs.Any(n => n.Mood == NpcMood.Searching);
        if (anyHostile && !dream.IsHostile)
        {
            dream.IsHostile = true;
            dream.HostileEpisodes++;
            ctx.RecordWorld(ActionTypes.HostileEpisode);
            ctx.Events.Publish(new DreamTurnedHostile(ctx.Tick));
        }
        else if (!anyHunting && dream.IsHostile)
        {
            dream.IsHostile = false;
            ctx.Events.Publish(new DreamCalmed(ctx.Tick));
        }
    }

    /// <summary>Clears the current path.</summary>
    public static void StopMoving(NpcState npc)
    {
        npc.Path.Clear();
        npc.PathIndex = 0;
        npc.PathGoal = null;
        npc.Speed = 0;
    }
}
