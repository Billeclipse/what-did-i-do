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
            if (Detour(ctx, npc, config.Staff)) continue;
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

    /// <summary>
    /// Blocked by someone for a while: re-plan around occupied tiles. If there is no way round (a 1-wide door), a calm NPC
    /// gives way — the player always, another calm NPC by a fixed id order — by stepping aside for a moment.
    /// Returns true while the NPC is busy giving way (its normal behaviour is skipped).
    /// </summary>
    private static bool Detour(WorldContext ctx, NpcState npc, bool staff)
    {
        var cfg = ctx.Balance.Collision;
        if (npc.GiveWayRemaining > 0)
        {
            npc.GiveWayRemaining -= ctx.Dt;
            // Reached the side tile but still standing on the player's route: keep making room.
            if (!npc.HasPath && npc.BlockedByWasPlayer && OnPlayerRoute(ctx, GridPos.FromWorld(npc.Position)) &&
                StepAsideTile(ctx, npc, ctx.State.Player.Position) is { } further)
            {
                npc.Path = new List<GridPos> { further };
                npc.PathIndex = 0;
            }

            if (npc.GiveWayRemaining <= 0) npc.PathGoal = null; // re-plan the real leg afterwards
            return true;
        }

        var pursuing = npc.Mood is not (NpcMood.Friendly or NpcMood.Calming);
        var patience = !pursuing && npc.BlockedBy == ActorIds.Player ? 4f : 1f;
        if (npc.BlockedSeconds < cfg.BlockedRepathSeconds * patience || npc.PathGoal is not { } goal) return false;
        npc.BlockedSeconds = 0;

        // Two NPCs blocking each other must not both swerve the same way forever: exactly one of them moves
        // (a calm one before a pursuer, otherwise by a fixed id order); the other keeps its path and waits.
        if (npc.BlockedBy is { } blockerId && ctx.State.Npcs.FirstOrDefault(n => n.Id == blockerId) is { BlockedBy: var back } mutual &&
            back == npc.Id)
        {
            var otherPursuing = mutual.Mood is not (NpcMood.Friendly or NpcMood.Calming);
            var iGo = pursuing != otherPursuing ? !pursuing : string.CompareOrdinal(npc.Id, mutual.Id) > 0;
            if (!iGo) return false;
        }

        if (NpcNavigator.TryDetour(ctx, npc, goal, allowRestricted: staff || pursuing) || pursuing) return false;

        var yields = npc.BlockedBy == ActorIds.Player ||
                     (npc.BlockedBy is { } other && ctx.State.Npcs.FirstOrDefault(n => n.Id == other) is { } blocker &&
                      blocker.Mood is NpcMood.Friendly or NpcMood.Calming && string.CompareOrdinal(npc.Id, other) > 0);
        var away = npc.BlockedBy == ActorIds.Player ? ctx.State.Player.Position : ctx.State.Npcs.First(n => n.Id == npc.BlockedBy).Position;
        if (!yields || StepAsideTile(ctx, npc, away) is not { } aside) return false;
        npc.BlockedByWasPlayer = npc.BlockedBy == ActorIds.Player;
        npc.Path = new List<GridPos> { aside };
        npc.PathIndex = 0;
        npc.Speed = ctx.Lookup.Npcs[npc.Id].WalkSpeed;
        npc.GiveWayRemaining = cfg.GiveWaySeconds;
        return true;
    }

    /// <summary>
    /// A free neighbouring tile to step into, preferring tiles off the player's upcoming route, then the one farthest
    /// from whoever is in the way (deterministic). Null if boxed in.
    /// </summary>
    private static GridPos? StepAsideTile(WorldContext ctx, NpcState npc, Vec2 away)
    {
        var here = GridPos.FromWorld(npc.Position);
        GridPos? best = null;
        var bestScore = float.NegativeInfinity;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dy == 0) continue;
            var tile = new GridPos(here.X + dx, here.Y + dy);
            if (!ctx.Map.IsWalkable(tile) || Bodies.Overlaps(ctx, tile.Center, ctx.Balance.Collision.NpcRadius, npc.Id)) continue;
            if (dx != 0 && dy != 0 && (!ctx.Map.IsWalkable(new GridPos(here.X + dx, here.Y)) || !ctx.Map.IsWalkable(new GridPos(here.X, here.Y + dy)))) continue;
            var distance = Vec2.Distance(tile.Center, away);
            if (distance <= Vec2.Distance(npc.Position, away) - 0.25f) continue; // never step towards them
            var score = distance + (OnPlayerRoute(ctx, tile) ? 0f : 10f);
            if (score > bestScore + 1e-4f)
            {
                best = tile;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>True if the tile is one of the next few tiles of the player's autopilot route.</summary>
    private static bool OnPlayerRoute(WorldContext ctx, GridPos tile)
    {
        var p = ctx.State.Player;
        if (p.AutoPath is not { } path) return false;
        for (var i = p.AutoPathIndex; i < Math.Min(path.Count, p.AutoPathIndex + 4); i++)
            if (path[i] == tile) return true;
        return false;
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
