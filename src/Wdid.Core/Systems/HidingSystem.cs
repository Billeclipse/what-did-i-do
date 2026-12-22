using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Enters/leaves hiding spots on request. Hiding is refused when no spot is in reach or a hostile NPC is watching.
/// Diving into a bush in front of people is itself judged (it happens before the player disappears from view).
/// Changing clothes at a uniform spot (<see cref="RoleChanging"/>) is part of this stage, after entering or leaving.
/// </summary>
public sealed class HidingSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        if (ctx.Frame.HideRequested)
        {
            var player = ctx.State.Player;
            if (!player.Hidden) TryHide(ctx, player);
            else if (!JustHid(ctx)) Leave(ctx, forced: false);
        }

        RoleChanging.Update(ctx);
    }

    /// <summary>A searching NPC found the player: they are pushed out of the spot.</summary>
    public static void ForceOut(WorldContext ctx, string spotId)
    {
        if (ctx.State.Player.Hidden && ctx.State.Player.HidingSpotId == spotId) Leave(ctx, forced: true);
    }

    private static bool JustHid(WorldContext ctx)
    {
        var records = ctx.Log.Records;
        for (var i = records.Count - 1; i >= 0; i--)
            if (records[i].ActionType == ActionTypes.Hide) return (ctx.Tick - records[i].Tick) * ctx.Dt < ctx.Balance.Hiding.StaySeconds;
        return false;
    }

    private static void TryHide(WorldContext ctx, PlayerState player)
    {
        var (spot, distance) = ctx.Config.Level.HidingSpots
            .Select(s => (Spot: s, Distance: Vec2.Distance(new GridPos(s.X, s.Y).Center, player.Position)))
            .OrderBy(x => x.Distance)
            .FirstOrDefault();
        if (spot is null || distance > ctx.Balance.Hiding.HideRange)
        {
            var near = spot is not null && distance <= ctx.Balance.Hiding.MarkRange;
            ctx.Events.Publish(new HideRefused(ctx.Tick, near ? "Too far from a hiding place — get right next to it." : "There is nowhere to hide here.", spot?.Id));
            return;
        }

        if (Bodies.Overlaps(ctx, new GridPos(spot.X, spot.Y).Center, ctx.Balance.Player.Radius, ActorIds.Player))
        {
            ctx.Events.Publish(new HideRefused(ctx.Tick, "Someone is standing in the way."));
            return;
        }

        if (ctx.State.Npcs.Any(n => n.Mood == NpcMood.Hostile && n.SeesPlayer))
        {
            ctx.Events.Publish(new HideRefused(ctx.Tick, "They are watching you — break line of sight first!"));
            return;
        }

        // Recorded (and therefore judged and perceived) while the player is still visible: whoever sees it, notices it.
        ctx.RecordPlayerAction(ActionTypes.Hide, properties: new Dictionary<string, string>
        {
            ["target"] = spot.Id, ["targetName"] = spot.Kind.Replace('_', ' '), ["hideAnomaly"] = WorldContext.Num(spot.HideAnomaly),
        });

        player.Hidden = true;
        player.HidingSpotId = spot.Id;
        player.Position = new GridPos(spot.X, spot.Y).Center;
        player.AutoPath = null;
        player.MoveIntent = Vec2.Zero;
        player.JumpRemaining = 0;
        player.KnockbackRemaining = 0;
        player.Velocity = Vec2.Zero;
        PlayerPlacement.Settle(ctx);
        foreach (var npc in ctx.State.Npcs.Where(n => ctx.Frame.SightOfPlayer.GetValueOrDefault(n.Id) > 0))
            npc.LastKnownPlayerPosition = player.Position; // anyone watching knows exactly where you went
        ctx.State.MiniGames.SessionSuccesses = 0;
        ctx.State.MiniGames.Cooldown = ctx.Balance.Calming.StartDelaySeconds;
        ctx.Events.Publish(new PlayerHidden(ctx.Tick, spot.Id));
    }

    private static void Leave(WorldContext ctx, bool forced)
    {
        var player = ctx.State.Player;
        var spotId = player.HidingSpotId ?? "";
        RoleChanging.Cancel(player);
        player.Hidden = false;
        player.HidingSpotId = null;
        PlayerPlacement.Settle(ctx);
        ctx.State.MiniGames.SessionSuccesses = 0;
        ctx.State.MiniGames.ActiveGameId = null;
        ctx.State.MiniGames.ActiveGameState = null;
        ctx.RecordWorld(ActionTypes.Unhide, ActorIds.Player, new Dictionary<string, string>
        {
            ["spot"] = spotId, ["forced"] = forced ? "true" : "false",
        });
        ctx.Events.Publish(new PlayerLeftHiding(ctx.Tick, spotId, forced));
    }
}
