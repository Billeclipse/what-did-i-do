using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Runs the Projection state machine and the behaviour of each state: routine (Friendly/Calming), stare (Uneasy),
/// follow at a distance (Suspicious), chase and push (Hostile), and search hiding spots (Searching).
/// Also tracks hostile episodes of the dream as a whole, and the requests of the people a worn role serves (<see cref="RoleDuties"/>).
/// </summary>
public sealed class NpcBehaviourSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        RoleDuties.Update(ctx); // requests are raised by the people the role serves (they need to have seen the player)
        foreach (var npc in ctx.State.Npcs)
        {
            var config = ctx.Lookup.Npcs[npc.Id];
            if (!config.Contact)
            {
                npc.MoodSeconds += ctx.Dt;
                npc.AttackCooldown = MathF.Max(0, npc.AttackCooldown - ctx.Dt);
                var next = NpcStateMachine.Next(npc.Mood, npc.Suspicion, npc.MoodSeconds, npc.SeesPlayer, npc.UnseenSeconds, ctx.Balance.States);
                if (next != npc.Mood) ChangeMood(ctx, npc, next);
            }

            if (Detour(ctx, npc, config.Staff) || CheckTicket(ctx, npc) || ClearDoorway(ctx, npc)) continue;
            if (config.Contact) RoutineBehaviour.Update(ctx, npc);
            else Behave(ctx, npc);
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
            // Reached the side tile but still standing in the way of whoever it yields to: keep making room.
            if (!npc.HasPath && npc.GiveWayFor is { } yieldingTo && InTheWayOf(ctx, GridPos.FromWorld(npc.Position), yieldingTo) &&
                StepAsideTile(ctx, npc, PositionOf(ctx, yieldingTo), yieldingTo) is { } further)
            {
                npc.Path = new List<GridPos> { further };
                npc.PathIndex = 0;
            }

            if (npc.GiveWayRemaining <= 0)
            {
                npc.PathGoal = null; // re-plan the real leg afterwards
                npc.ApproachTargetTile = null;
            }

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
        var yieldTo = npc.BlockedBy!;
        if (!yields || StepAsideTile(ctx, npc, PositionOf(ctx, yieldTo), yieldTo) is not { } aside) return false;
        npc.GiveWayFor = yieldTo;
        npc.Path = new List<GridPos> { aside };
        npc.PathIndex = 0;
        npc.Speed = ctx.Lookup.Npcs[npc.Id].WalkSpeed;
        npc.GiveWayRemaining = cfg.GiveWaySeconds;
        return true;
    }

    /// <summary>
    /// Inspector checking the player's ticket: faces them for <c>ticketCheckSeconds</c>; afterwards passing the gates is normal.
    /// Returns true while busy.
    /// </summary>
    private static bool CheckTicket(WorldContext ctx, NpcState npc)
    {
        if (npc.TicketCheckRemaining <= 0) return false;
        npc.Speed = 0;
        var look = (ctx.State.Player.Position - npc.Position).Normalized();
        if (!look.IsZero) npc.Facing = look;
        npc.TicketCheckRemaining -= ctx.Dt;
        if (npc.TicketCheckRemaining > 0) return true;
        npc.TicketCheckRemaining = 0;
        ctx.State.Player.TicketChecked = true;
        ctx.Events.Publish(new HintShown(ctx.Tick, "Ticket checked — the gates are yours."));
        return true;
    }

    private static bool StartGivingWay(WorldContext ctx, NpcState npc, string yieldTo, float seconds)
    {
        if (StepAsideTile(ctx, npc, PositionOf(ctx, yieldTo), yieldTo) is not { } aside) return false;
        npc.Waiting = false;
        npc.GiveWayFor = yieldTo;
        npc.Path = new List<GridPos> { aside };
        npc.PathIndex = 0;
        npc.PathGoal = null;
        npc.Speed = ctx.Lookup.Npcs[npc.Id].WalkSpeed;
        npc.GiveWayRemaining = seconds;
        return true;
    }

    /// <summary>
    /// A calm or uneasy NPC standing still in a 1-tile chokepoint (a narrow door, the alley) steps aside when the player keeps
    /// pressing against it, so nobody can plug a doorway the mission needs. Returns true when it starts giving way.
    /// </summary>
    private static bool ClearDoorway(WorldContext ctx, NpcState npc)
    {
        var p = ctx.State.Player;
        if (npc.Mood is not (NpcMood.Friendly or NpcMood.Calming or NpcMood.Uneasy) || npc.GiveWayRemaining > 0) return false;
        if (npc.HasPath && npc.Speed > 0) return false; // walking NPCs are handled by Detour
        var here = GridPos.FromWorld(npc.Position);
        if (!IsChokepoint(ctx, here)) return false;
        if (p.BodyBlockedBy != npc.Id || p.BodyBlockedSeconds < ctx.Balance.Collision.BlockedRepathSeconds) return false;
        return StartGivingWay(ctx, npc, ActorIds.Player, seconds: ctx.Balance.Collision.GiveWaySeconds);
    }

    /// <summary>A walkable tile with solid tiles on both sides along one axis (a 1-tile-wide passage).</summary>
    public static bool IsChokepoint(WorldContext ctx, GridPos t) =>
        ctx.Map.IsWalkable(t) &&
        ((!ctx.Map.IsWalkable(new GridPos(t.X - 1, t.Y)) && !ctx.Map.IsWalkable(new GridPos(t.X + 1, t.Y))) ||
         (!ctx.Map.IsWalkable(new GridPos(t.X, t.Y - 1)) && !ctx.Map.IsWalkable(new GridPos(t.X, t.Y + 1))));

    private static Vec2 PositionOf(WorldContext ctx, string actorId) =>
        actorId == ActorIds.Player ? ctx.State.Player.Position : ctx.State.Npcs.First(n => n.Id == actorId).Position;

    /// <summary>True if the tile is where <paramref name="actorId"/> is or is about to go (player: route / straight ahead).</summary>
    private static bool InTheWayOf(WorldContext ctx, GridPos tile, string actorId)
    {
        if (actorId == ActorIds.Player) return InPlayersWay(ctx, tile);
        var other = ctx.State.Npcs.First(n => n.Id == actorId);
        if (GridPos.FromWorld(other.Position) == tile) return true;
        for (var i = other.PathIndex; i < Math.Min(other.Path.Count, other.PathIndex + 3); i++)
            if (other.Path[i] == tile) return true;
        return false;
    }

    /// <summary>
    /// A free neighbouring tile to step into, preferring tiles out of the way of <paramref name="yieldTo"/>, then the one
    /// farthest from them (deterministic). Null if boxed in.
    /// </summary>
    private static GridPos? StepAsideTile(WorldContext ctx, NpcState npc, Vec2 away, string yieldTo)
    {
        var here = GridPos.FromWorld(npc.Position);
        GridPos? best = null;
        var bestScore = float.NegativeInfinity;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dy == 0) continue;
            var tile = new GridPos(here.X + dx, here.Y + dy);
            if (!ctx.Map.IsWalkable(tile) || TrainTraffic.IsOffLimits(ctx, npc, ctx.Map.TileAt(tile)) || Bodies.Overlaps(ctx, tile.Center, ctx.Balance.Collision.NpcRadius, npc.Id)) continue;
            if (dx != 0 && dy != 0 && (!ctx.Map.IsWalkable(new GridPos(here.X + dx, here.Y)) || !ctx.Map.IsWalkable(new GridPos(here.X, here.Y + dy)))) continue;
            var distance = Vec2.Distance(tile.Center, away);
            if (distance <= Vec2.Distance(npc.Position, away) - 0.25f) continue; // never step towards them
            var score = distance + (InTheWayOf(ctx, tile, yieldTo) ? 0f : 10f);
            if (score > bestScore + 1e-4f)
            {
                best = tile;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>
    /// True if the tile is one of the next few tiles of the player's autopilot route, or (when walking by hand) lies
    /// straight ahead of the player within a few tiles.
    /// </summary>
    private static bool InPlayersWay(WorldContext ctx, GridPos tile)
    {
        var p = ctx.State.Player;
        if (p.AutoPath is { } path)
        {
            for (var i = p.AutoPathIndex; i < Math.Min(path.Count, p.AutoPathIndex + 4); i++)
                if (path[i] == tile) return true;
            return false;
        }

        var offset = tile.Center - p.Position;
        return offset.Length <= 3f && Vec2.Dot(offset.Normalized(), p.Facing.Normalized()) > 0.9f;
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
                Follow(ctx, npc, ctx.Balance.States.FollowDistance, ctx.Balance.Npc.FollowSpeed, chase: false);
                break;
            case NpcMood.Hostile:
                npc.Activity = "chasing";
                Follow(ctx, npc, 0, ctx.Balance.Npc.ChaseSpeed, chase: true);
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

    /// <summary>
    /// Follow (keep <paramref name="keepDistance"/>) or chase (<paramref name="chase"/>): path to the approach tile nearest
    /// to the target; a chaser then closes the last gap directly, so even a player standing on a table can be reached.
    /// A chaser whose direct step stays wedged re-plans (<see cref="Unwedge"/>) instead of standing there forever.
    /// </summary>
    private static void Follow(WorldContext ctx, NpcState npc, float keepDistance, float speed, bool chase)
    {
        if (Target(ctx, npc) is not { } target)
        {
            npc.Speed = 0;
            return;
        }

        if (Vec2.Distance(npc.Position, target) <= keepDistance)
        {
            StopMoving(npc);
            FaceTarget(ctx, npc);
            return;
        }

        npc.RepathCooldown -= ctx.Dt;
        var targetTile = GridPos.FromWorld(target);
        var range = chase ? ctx.Balance.States.AttackRange : keepDistance;
        if (chase && !npc.HasPath && npc.DirectStuckSeconds >= ctx.Balance.Collision.BlockedRepathSeconds)
        {
            Unwedge(ctx, npc, target, range);
            npc.ApproachTargetTile = targetTile;
        }
        else if (npc.ApproachTargetTile != targetTile && (npc.RepathCooldown <= 0 || !npc.HasPath))
        {
            NpcNavigator.SetApproachPath(ctx, npc, target, range, allowRestricted: true);
            npc.ApproachTargetTile = targetTile;
        }

        npc.DirectTarget = chase && !npc.HasPath ? target : null;
        if (!chase && !npc.HasPath) FaceTarget(ctx, npc);
        npc.Speed = speed;
    }

    /// <summary>
    /// A chaser whose direct step made no progress for a while (the approach planner said "already there" from the edge of
    /// a tile, and the straight line runs into a corner): first walk to the centre of the tile it stands in, from where the
    /// line to the target is clear; if it already stood there, pick another approach tile. Either way it moves again.
    /// </summary>
    private static void Unwedge(WorldContext ctx, NpcState npc, Vec2 target, float range)
    {
        npc.DirectStuckSeconds = 0;
        var here = GridPos.FromWorld(npc.Position);
        if (Vec2.Distance(npc.Position, here.Center) > ctx.Balance.Npc.ArriveDistance)
        {
            npc.Path = new List<GridPos> { here };
            npc.PathIndex = 0;
            npc.PathGoal = here;
            npc.DirectTarget = null;
            npc.RepathCooldown = ctx.Balance.Npc.RepathSeconds;
            return;
        }

        NpcNavigator.SetApproachPath(ctx, npc, target, range, allowRestricted: true, exclude: here);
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
        player.KnockbackRemaining = ctx.Balance.Player.KnockbackSeconds; // the auto-walk resumes (re-planned) afterwards
        if (player.IsJumping)
        {
            player.JumpRemaining = 0; // the hit cancels the jump: land wherever that leaves you
            PlayerPlacement.Settle(ctx);
        }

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
        npc.DirectTarget = null;
        npc.DirectStuckSeconds = 0;
        npc.ApproachTargetTile = null;
        npc.Speed = 0;
    }
}
