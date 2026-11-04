using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Turns this tick's <see cref="ICommand"/>s into intents (movement, run, jump) and instant actions
/// (interact, take, bend), recording each action for the dream to judge.
/// </summary>
public sealed class InputSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var player = ctx.State.Player;
        foreach (var command in ctx.Commands)
        {
            switch (command)
            {
                case HideCommand:
                    ctx.Frame.HideRequested = true;
                    break;
                case MiniGameInputCommand mg:
                    ctx.Frame.MiniGameInputs.Add(mg.Input);
                    break;
                case RunCommand run:
                    player.RunHeld = run.Running;
                    break;
                case MoveCommand move:
                    player.MoveIntent = move.Direction.Normalized();
                    player.AutoPath = null;
                    break;
                case MoveToCommand moveTo:
                    StartAutopilot(ctx, player, moveTo);
                    break;
                case JumpCommand when CanAct(player) && !player.IsJumping:
                    var dir = !player.MoveIntent.IsZero ? player.MoveIntent : player.Facing;
                    player.JumpDirection = dir.Normalized();
                    player.JumpRemaining = ctx.Balance.Player.JumpSeconds;
                    player.JumpCrossedBarrier = false;
                    player.AutoPath = null;
                    break;
                case InteractCommand when CanAct(player):
                    Interact(ctx, player);
                    break;
                case TakeItemCommand take when CanAct(player):
                    var item = NearestItem(ctx, player, take.ItemId);
                    if (item is not null) Take(ctx, player, item);
                    break;
                case BendCommand when CanAct(player):
                    Bend(ctx, player);
                    break;
            }
        }
    }

    private static bool CanAct(PlayerState p) => !p.Hidden && p.KnockbackRemaining <= 0;

    private static void StartAutopilot(WorldContext ctx, PlayerState player, MoveToCommand cmd)
    {
        var goal = new GridPos(cmd.X, cmd.Y);
        player.AutoPath = PlayerPathing.Plan(ctx, goal, avoidEveryone: false);
        player.AutoGoal = goal;
        player.BlockedSeconds = 0;
        player.AutoPathIndex = 0;
        player.AutoRun = cmd.Run;
        player.MoveIntent = Vec2.Zero;
    }

    private static void Interact(WorldContext ctx, PlayerState player)
    {
        var range = ctx.Balance.Player.InteractRange;
        var step = ctx.CurrentStep.Objective;

        // 1. The current objective's priority target (the hand-over contact) first, so a crowd never steals the interaction.
        if (ctx.Objectives.Get(step.Type).PriorityInteractionTarget(step) is { } contactId &&
            ctx.State.Npcs.FirstOrDefault(n => n.Id == contactId) is { } contact &&
            Vec2.Distance(contact.Position, player.Position) <= range)
        {
            ctx.Frame.Interactions.Add(contact.Id);
            return;
        }

        // 2. Items, 3. props with an interaction, 4. talk to the nearest NPC.
        var item = NearestItem(ctx, player, null);
        if (item is not null)
        {
            Take(ctx, player, item);
            return;
        }

        var prop = ctx.Config.Level.Props
            .Where(p => p.Interaction is not null && Vec2.Distance(new GridPos(p.X, p.Y).Center, player.Position) <= range)
            .OrderBy(p => Vec2.Distance(new GridPos(p.X, p.Y).Center, player.Position))
            .FirstOrDefault();
        if (prop is not null)
        {
            var state = ctx.State.Props.First(s => s.Id == prop.Id);
            state.TimesUsed++;
            ctx.Frame.Interactions.Add(prop.Id);
            ctx.RecordPlayerAction(prop.Interaction!, properties: new Dictionary<string, string>
            {
                ["target"] = prop.Id, ["targetName"] = ctx.Lookup.NameOf(prop.Id),
            });
            if (prop.GivesItem is { } given && !player.Inventory.Contains(given)) player.Inventory.Add(given);
            return;
        }

        var npc = ctx.State.Npcs
            .Where(n => Vec2.Distance(n.Position, player.Position) <= range)
            .OrderBy(n => Vec2.Distance(n.Position, player.Position))
            .FirstOrDefault();
        if (npc is not null)
        {
            ctx.Frame.Interactions.Add(npc.Id);
            ctx.RecordPlayerAction(ActionTypes.Talk, properties: new Dictionary<string, string>
            {
                ["target"] = npc.Id, ["targetName"] = ctx.Lookup.NameOf(npc.Id),
            });
        }
    }

    private static ItemState? NearestItem(WorldContext ctx, PlayerState player, string? id) =>
        ctx.State.Items
            .Where(i => i.OnGround && (id is null || i.Id == id) &&
                        Vec2.Distance(i.Position, player.Position) <= ctx.Balance.Player.InteractRange)
            .OrderBy(i => Vec2.Distance(i.Position, player.Position))
            .FirstOrDefault();

    private static void Take(WorldContext ctx, PlayerState player, ItemState item)
    {
        var config = ctx.Lookup.Items[item.Id];
        item.CarriedBy = ActorIds.Player;
        player.Inventory.Add(item.Id);
        ctx.RecordPlayerAction(ActionTypes.TakeItem, properties: new Dictionary<string, string>
        {
            ["target"] = item.Id, ["targetName"] = config.Name, ["theftScore"] = WorldContext.Num(config.TheftScore),
        });
        ctx.Events.Publish(new ItemTaken(ctx.Tick, item.Id));
    }

    private static void Bend(WorldContext ctx, PlayerState player)
    {
        var prop = ctx.Config.Level.Props
            .Where(p => p.Bendable && Vec2.Distance(new GridPos(p.X, p.Y).Center, player.Position) <= ctx.Balance.Player.BendRange)
            .OrderBy(p => Vec2.Distance(new GridPos(p.X, p.Y).Center, player.Position))
            .FirstOrDefault();
        if (prop is null) return;
        var state = ctx.State.Props.First(s => s.Id == prop.Id);
        state.Bent = !state.Bent;
        ctx.RecordPlayerAction(ActionTypes.Bend, properties: new Dictionary<string, string>
        {
            ["target"] = prop.Id, ["targetName"] = ctx.Lookup.NameOf(prop.Id),
        });
        ctx.Events.Publish(new PropBent(ctx.Tick, prop.Id, state.Bent));
    }
}
