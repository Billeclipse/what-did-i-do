using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// The train as a thing that moves (<see cref="TrainConfig"/>): its passengers come and go with it, its tiles are closed
/// while it rolls, and whoever is on them then is set down on the platform, so nobody is ever driven over. Driven only by
/// the departure clock in <see cref="MissionState"/>; the first train has no countdown, so it rolls in from the moment it
/// is announced. Without a train config the train is simply there or not and nothing here does anything.
/// </summary>
public static class TrainTraffic
{
    /// <summary>What the train is doing and how far along it is (0..1 while arriving or leaving).</summary>
    public static (TrainPhase Phase, float Progress) Of(TrainConfig? train, MissionState mission)
    {
        if (train is null || mission.TrainTimer < 0) return mission.TrainPresent ? (TrainPhase.Standing, 1f) : (TrainPhase.Away, 0f);
        if (mission.TrainPresent)
        {
            var since = mission.TrainWaitSeconds - mission.TrainTimer;
            return mission.TrainsMissed == 0 && since < train.ArriveSeconds
                ? (TrainPhase.Arriving, Math.Clamp(since / train.ArriveSeconds, 0f, 1f))
                : (TrainPhase.Standing, 1f);
        }

        var gone = mission.TrainNextSeconds - mission.TrainTimer;
        if (gone < train.LeaveSeconds) return (TrainPhase.Leaving, Math.Clamp(gone / train.LeaveSeconds, 0f, 1f));
        return mission.TrainTimer <= train.ArriveSeconds
            ? (TrainPhase.Arriving, 1f - (mission.TrainTimer / train.ArriveSeconds))
            : (TrainPhase.Away, 0f);
    }

    /// <summary>True while the train can be boarded.</summary>
    public static bool Stands(WorldContext ctx) => Of(ctx.Config.Mission.Train, ctx.State.Mission).Phase == TrainPhase.Standing;

    /// <summary>True for a tile the train is rolling over right now: solid to everyone.</summary>
    public static bool IsClosed(WorldContext ctx, TileInfo tile) =>
        ctx.Config.Mission.Train is { } train && tile.ZoneId == train.Zone && IsMoving(Of(train, ctx.State.Mission).Phase);

    /// <summary>
    /// True for a tile this Projection does not walk onto: one the train rolls over, and the empty rails unless it is
    /// after the player (someone already down there may walk off them).
    /// </summary>
    public static bool IsOffLimits(WorldContext ctx, NpcState npc, TileInfo tile)
    {
        if (ctx.Config.Mission.Train is not { } train || tile.ZoneId != train.Zone) return false;
        var phase = Of(train, ctx.State.Mission).Phase;
        return IsMoving(phase) || (phase == TrainPhase.Away && npc.Mood is NpcMood.Friendly or NpcMood.Calming && ctx.Map.TileAt(npc.Position).ZoneId != train.Zone);
    }

    /// <summary>
    /// Called once per tick after the departure clock moved on; <paramref name="before"/> is what <see cref="Of"/> said
    /// before that.
    /// </summary>
    public static void Update(WorldContext ctx, (TrainPhase Phase, float Progress) before)
    {
        if (ctx.Config.Mission.Train is not { } train) return;

        // On board life goes on, so whoever comes back is where their round would have had them anyway.
        if (ctx.State.Riding is { } riding)
            foreach (var npc in riding) RoutineBehaviour.Update(ctx, npc);

        var now = Of(train, ctx.State.Mission);
        if (now.Phase == TrainPhase.Arriving && before.Phase != TrainPhase.Arriving) ctx.Events.Publish(new TrainArriving(ctx.Tick));
        if (DoorsOpen(train, now) != DoorsOpen(train, before)) ctx.Events.Publish(new TrainDoorsMoved(ctx.Tick, DoorsOpen(train, now)));
        if (now.Phase != before.Phase || (now.Phase == TrainPhase.Standing && ctx.State.Riding is not null))
        {
            SyncRiders(ctx.Config, ctx.State, ctx.Map);
            CloseRequestOfRider(ctx);
        }

        if (IsMoving(now.Phase)) ClearTheRails(ctx, train);
    }

    /// <summary>
    /// Puts the train's own people where the train is: into the world while it stands, out of it otherwise. One who has
    /// left the train (after the player) when it goes stays behind and boards the next.
    /// </summary>
    public static void SyncRiders(GameConfig config, WorldState state, WorldMap map)
    {
        if (config.Mission.Train is not { } train) return;
        if (Of(train, state.Mission).Phase == TrainPhase.Standing)
        {
            if (state.Riding is null) return;
            var everyone = state.Everyone.ToDictionary(n => n.Id);
            state.Riding = null;
            state.Npcs = config.Level.Npcs.Select(n => everyone[n.Id]).ToList(); // the level's order, as if they had never been away
            return;
        }

        var homes = config.Level.Npcs.Select(n => (n.Id, Tile: new GridPos(n.X, n.Y))).Where(n => map.TileAt(n.Tile).ZoneId == train.Zone).ToDictionary(n => n.Id, n => n.Tile);
        var leaving = state.Npcs.Where(n => homes.ContainsKey(n.Id) && map.TileAt(n.Position).ZoneId == train.Zone).ToList();
        if (leaving.Count == 0) return;
        foreach (var npc in leaving) TakeSeat(npc, homes[npc.Id].Center);
        state.Npcs = state.Npcs.Except(leaving).ToList(); // a new list: the views notice that the cast changed
        state.Riding = (state.Riding ?? new List<NpcState>()).Concat(leaving).ToList();
        foreach (var npc in state.Npcs.Where(n => n.GiveWayFor is { } id && homes.ContainsKey(id)))
        {
            npc.GiveWayFor = null;
            npc.GiveWayRemaining = 0;
        }
    }

    /// <summary>Back in their place and out of the chase; what they think of the player fades on board as it does anywhere.</summary>
    private static void TakeSeat(NpcState npc, Vec2 seat)
    {
        npc.SeesPlayer = false;
        npc.LastKnownPlayerPosition = null;
        npc.GiveWayFor = null;
        npc.GiveWayRemaining = 0;
        if (npc.Position == seat && npc.Mood == NpcMood.Friendly) return;
        npc.Position = seat;
        npc.Mood = NpcMood.Friendly;
        npc.MoodSeconds = 0;
        npc.SearchQueue.Clear();
        npc.InspectingSpotId = null;
        NpcBehaviourSystem.StopMoving(npc);
        RoutineBehaviour.Resume(npc);
    }

    /// <summary>A passenger who asked for something and then left with the train was not left waiting: the request is over.</summary>
    private static void CloseRequestOfRider(WorldContext ctx)
    {
        var player = ctx.State.Player;
        if (player.DutyRequesterId is not { } id || ctx.State.Riding?.Any(n => n.Id == id) != true) return;
        RoleDuties.Clear(player);
        player.DutyCooldown = ctx.Config.Roles?.Duty?.CooldownSeconds ?? 0;
    }

    private static bool IsMoving(TrainPhase phase) => phase is TrainPhase.Arriving or TrainPhase.Leaving;

    private static bool DoorsOpen(TrainConfig train, (TrainPhase Phase, float Progress) at) =>
        at.Phase == TrainPhase.Standing || (at.Phase == TrainPhase.Arriving && (1f - at.Progress) * train.ArriveSeconds <= train.DoorSeconds);

    /// <summary>Everyone still on (or leaning over) the rails steps back onto the nearest free platform tile.</summary>
    private static void ClearTheRails(WorldContext ctx, TrainConfig train)
    {
        var mover = new BodyMover(ctx.Map);
        bool InTheWay(Vec2 at, float radius) => mover.Overlaps(at, radius, t => t.ZoneId == train.Zone);
        var player = ctx.State.Player;
        if (InTheWay(player.Position, ctx.Balance.Player.Radius))
        {
            var from = player.Position;
            player.Position = PlatformSpot(ctx, train, from, ctx.Balance.Player.Radius, ActorIds.Player);
            player.Velocity = Vec2.Zero;
            player.JumpRemaining = 0;
            player.KnockbackRemaining = 0;
            player.Elevated = false;
            if (player.AutoPath is not null && player.AutoGoal is { } goal)
            {
                player.AutoPath = PlayerPathing.Plan(ctx, goal, avoidEveryone: false);
                player.AutoPathIndex = 0;
            }

            ctx.Events.Publish(new SetDown(ctx.Tick, ActorIds.Player, from, player.Position));
        }

        foreach (var npc in ctx.State.Npcs)
        {
            if (!InTheWay(npc.Position, ctx.Balance.Collision.NpcRadius)) continue;
            var from = npc.Position;
            npc.Position = PlatformSpot(ctx, train, from, ctx.Balance.Collision.NpcRadius, npc.Id);
            NpcBehaviourSystem.StopMoving(npc); // whatever it was doing, it plans anew from here
            ctx.Events.Publish(new SetDown(ctx.Tick, npc.Id, from, npc.Position));
        }
    }

    private static Vec2 PlatformSpot(WorldContext ctx, TrainConfig train, Vec2 from, float radius, string selfId)
    {
        var best = Bodies.FreeSpotNear(ctx, from, radius, selfId); // only if the whole platform is taken
        var nearest = float.MaxValue;
        for (var y = 0; y < ctx.Map.Height; y++)
        for (var x = 0; x < ctx.Map.Width; x++)
        {
            var tile = new GridPos(x, y);
            var distance = Vec2.Distance(tile.Center, from);
            if (distance >= nearest || ctx.Map.TileAt(tile).ZoneId != train.PlatformZone || !ctx.Map.IsWalkable(tile) || Bodies.Overlaps(ctx, tile.Center, radius, selfId)) continue;
            nearest = distance;
            best = tile.Center;
        }

        return best;
    }
}
