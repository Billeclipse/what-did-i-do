using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// The only real penalty in the game: when Tension maxes out the dream collapses and the player respawns at the
/// current step's checkpoint with the inventory they had then. The town forgets everything (all NPCs Friendly).
/// </summary>
public static class DreamCollapse
{
    public static void Apply(WorldContext ctx)
    {
        var state = ctx.State;
        var player = state.Player;
        var mission = state.Mission;

        player.Position = Bodies.FreeSpotNear(ctx, mission.Checkpoint, ctx.Balance.Player.Radius, ActorIds.Player);
        player.Velocity = Vec2.Zero;
        player.MoveIntent = Vec2.Zero;
        player.AutoPath = null;
        player.JumpRemaining = 0;
        player.KnockbackRemaining = 0;
        if (player.Hidden)
            ctx.RecordWorld(ActionTypes.Unhide, ActorIds.Player, new Dictionary<string, string> { ["spot"] = player.HidingSpotId ?? "", ["forced"] = "true" });
        player.Hidden = false;
        player.HidingSpotId = null;
        player.LingerNpcId = null;
        player.LingerSeconds = 0;
        PlayerPlacement.Settle(ctx);
        player.ZoneId = ctx.Map.TileAt(player.Position).ZoneId;
        player.Inventory = mission.CheckpointInventory.ToList();
        foreach (var item in state.Items.Where(i => !i.Delivered))
        {
            if (player.Inventory.Contains(item.Id))
            {
                item.CarriedBy = ActorIds.Player;
            }
            else if (item.CarriedBy == ActorIds.Player)
            {
                var config = ctx.Lookup.Items[item.Id];
                item.CarriedBy = null;
                item.Position = new GridPos(config.X, config.Y).Center;
            }
        }

        foreach (var npc in state.Npcs)
        {
            npc.Suspicion = 0;
            npc.SeesPlayer = false;
            npc.LastKnownPlayerPosition = null;
            npc.SearchQueue.Clear();
            npc.InspectingSpotId = null;
            if (npc.Mood != NpcMood.Friendly) NpcBehaviourSystem.ChangeMood(ctx, npc, NpcMood.Friendly);
        }

        state.MiniGames.ActiveGameId = null;
        state.MiniGames.ActiveGameState = null;
        state.MiniGames.SessionSuccesses = 0;
        state.Dream.Tension = 0;
        state.Dream.AttackPressure = 0;
        state.Dream.IsHostile = false;
        state.Dream.Collapses++;
        ctx.RecordWorld(ActionTypes.DreamCollapse, properties: new Dictionary<string, string> { ["step"] = ctx.CurrentStep.Id });
        ctx.Events.Publish(new DreamCollapsed(ctx.Tick, mission.StepIndex));
    }
}
