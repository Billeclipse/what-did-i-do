using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// The only real penalty in the game: when Tension maxes out the dream collapses and the step is rewound — the player
/// respawns at the step's checkpoint with the inventory (and role) they had then, and props and items go back to how they were when
/// the step began (a cabinet bent open is locked again, a picked pocket is full again). The town calms down but doesn't
/// forget completely: NPCs keep up to <c>tension.collapseResidualSuspicion</c> and their wariness, so a collapse never
/// costs less than it saves.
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
        player.RoleId = mission.CheckpointRoleId;
        RoleChanging.Cancel(player);
        RoleDuties.Clear(player);
        RestoreItems(ctx, state, mission);
        RestoreProps(state, mission);

        var residual = ctx.Balance.Tension.CollapseResidualSuspicion;
        var uneasyEnter = ctx.Balance.States.UneasyEnter;
        foreach (var npc in state.Npcs)
        {
            npc.Suspicion = MathF.Min(npc.Suspicion, residual);
            npc.SeesPlayer = false;
            npc.LastKnownPlayerPosition = null;
            npc.SearchQueue.Clear();
            npc.InspectingSpotId = null;
            var mood = npc.Suspicion >= uneasyEnter ? NpcMood.Uneasy : NpcMood.Friendly;
            if (npc.Mood != mood) NpcBehaviourSystem.ChangeMood(ctx, npc, mood);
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

        // Too many collapses in one stay: the step is rewound as always, and the next tick starts one layer up.
        if (ctx.Layer is { CollapsesToKick: > 0 } layer && state.Layer.Number > 1 &&
            state.Dream.Collapses - state.Layer.CollapsesAtStart >= layer.CollapsesToKick)
            state.Layer.KickPending = true;
    }

    /// <summary>
    /// Items go back to where they were when the step began: in the player's inventory, in an NPC's pocket or on the ground.
    /// Saves made before the snapshot existed fall back to the item's config tile.
    /// </summary>
    private static void RestoreItems(WorldContext ctx, WorldState state, MissionState mission)
    {
        var inventory = state.Player.Inventory;
        foreach (var item in state.Items.Where(i => !i.Delivered))
        {
            if (inventory.Contains(item.Id))
            {
                item.CarriedBy = ActorIds.Player;
                continue;
            }

            if (mission.CheckpointItems.FirstOrDefault(i => i.Id == item.Id) is { } before)
            {
                item.CarriedBy = before.CarriedBy == ActorIds.Player ? null : before.CarriedBy;
                item.Position = before.Position;
            }
            else if (item.CarriedBy == ActorIds.Player)
            {
                var config = ctx.Lookup.Items[item.Id];
                item.CarriedBy = null;
                item.Position = new GridPos(config.X, config.Y).Center;
            }
        }
    }

    private static void RestoreProps(WorldState state, MissionState mission)
    {
        foreach (var prop in state.Props)
        {
            if (mission.CheckpointProps.FirstOrDefault(p => p.Id == prop.Id) is not { } before) continue;
            prop.Bent = before.Bent;
            prop.Unlocked = before.Unlocked;
            prop.TimesUsed = before.TimesUsed;
        }
    }
}
