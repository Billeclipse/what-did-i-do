using Wdid.Core.Commands;
using Wdid.Core.Config;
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
            // In the dark after a collapse only the walking keys count (a key held or let go then must not be forgotten).
            if (ctx.State.Dream.BlackoutRemaining > 0 && command is not (MoveCommand or RunCommand or MoveToCommand)) continue;
            switch (command)
            {
                case HideCommand:
                    ctx.Frame.HideRequested = true;
                    break;
                case ChangeRoleCommand:
                    ctx.Frame.ChangeRoleRequested = true;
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
                case JumpCommand when CanAct(player) && !player.IsJumping && !player.Winded:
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
                    if (item is not null) TryTake(ctx, player, item);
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

        // An open request of the worn role, if the one who asked is within reach: serving it is what a waiter does.
        if (RoleDuties.TryStartServing(ctx)) return;

        // 2. Items on the ground (possibly locked away), 3. pockets, 4. props with an interaction, 5. NPCs (talk / show ticket).
        var item = NearestItem(ctx, player, null);
        if (item is not null)
        {
            TryTake(ctx, player, item);
            return;
        }

        var pocket = ctx.State.Items
            .Where(i => i.CarriedBy is { } owner && owner != ActorIds.Player && !i.Delivered &&
                        Vec2.Distance(i.Position, player.Position) <= range)
            .OrderBy(i => Vec2.Distance(i.Position, player.Position))
            .FirstOrDefault();
        if (pocket is not null)
        {
            Take(ctx, player, pocket, pickpocketFrom: pocket.CarriedBy);
            return;
        }

        var prop = ctx.Config.Level.Props
            .Where(p => p.Interaction is not null && Vec2.Distance(new GridPos(p.X, p.Y).Center, player.Position) <= range)
            .OrderBy(p => Vec2.Distance(new GridPos(p.X, p.Y).Center, player.Position))
            .FirstOrDefault();
        if (prop is not null)
        {
            UseProp(ctx, player, prop);
            return;
        }

        // Gatekeepers first (showing a ticket is the obvious thing to do there), then the nearest person.
        var npc = ctx.State.Npcs
            .Where(n => Vec2.Distance(n.Position, player.Position) <= range)
            .OrderBy(n => ctx.Lookup.Npcs[n.Id].ChecksTickets ? 0 : 1)
            .ThenBy(n => Vec2.Distance(n.Position, player.Position))
            .FirstOrDefault();
        if (npc is null)
        {
            RoleChanging.RefuseOutside(ctx);
            return;
        }

        ctx.Frame.Interactions.Add(npc.Id);
        var config = ctx.Lookup.Npcs[npc.Id];
        if (config.ChecksTickets && npc.TicketCheckRemaining <= 0 && !player.TicketChecked)
        {
            npc.TicketCheckRemaining = ctx.Balance.States.TicketCheckSeconds;
            ctx.RecordPlayerAction(ActionTypes.ShowTicket, properties: new Dictionary<string, string>
            {
                ["target"] = npc.Id, ["targetName"] = config.Name,
            });
            ctx.Events.Publish(new HintShown(ctx.Tick, $"The {config.Name.ToLowerInvariant()} checks your ticket…"));
            return;
        }

        ctx.RecordPlayerAction(ActionTypes.Talk, properties: new Dictionary<string, string>
        {
            ["target"] = npc.Id, ["targetName"] = config.Name,
        });
    }

    /// <summary>Uses a prop: queue rule (cutting the queue is recorded), then the interaction and what it hands out.</summary>
    private static void UseProp(WorldContext ctx, PlayerState player, PropConfig prop)
    {
        if (prop.ServesOnce && prop.GivesItem is { } served && player.Inventory.Contains(served))
        {
            ctx.Frame.Interactions.Add(prop.Id);
            return;
        }

        var state = ctx.State.Props.First(s => s.Id == prop.Id);
        var props = new Dictionary<string, string> { ["target"] = prop.Id, ["targetName"] = ctx.Lookup.NameOf(prop.Id) };
        var waited = prop.QueueZone is null || (player.ZoneId == prop.QueueZone && player.ZoneSeconds >= prop.QueueSeconds);
        if (!waited && prop.ImpatientAction is { } impatient) ctx.RecordPlayerAction(impatient, properties: props);
        state.TimesUsed++;
        ctx.Frame.Interactions.Add(prop.Id);
        ctx.RecordPlayerAction(prop.Interaction!, properties: props);
        if (prop.GivesItem is { } given && !player.Inventory.Contains(given)) player.Inventory.Add(given);
    }

    private static ItemState? NearestItem(WorldContext ctx, PlayerState player, string? id) =>
        ctx.State.Items
            .Where(i => i.OnGround && (id is null || i.Id == id) &&
                        Vec2.Distance(i.Position, player.Position) <= ctx.Balance.Player.InteractRange)
            .OrderBy(i => Vec2.Distance(i.Position, player.Position))
            .FirstOrDefault();

    /// <summary>Takes an item, unless it is locked away: with the key the lock is opened first, otherwise the player gets a hint.</summary>
    private static void TryTake(WorldContext ctx, PlayerState player, ItemState item)
    {
        var config = ctx.Lookup.Items[item.Id];
        if (config.LockedBy is { } lockId && ctx.State.Props.First(p => p.Id == lockId) is { Unlocked: false } lockState)
        {
            var lockConfig = ctx.Lookup.Props[lockId];
            if (lockConfig.UnlockItem is not { } key || !player.Inventory.Contains(key))
            {
                var how = lockConfig.UnlockItem is { } k ? $"find the {ctx.Lookup.NameOf(k)}" : "no key fits";
                var bend = lockConfig.BendUnlocks ? " — or bend it open (Q)" : "";
                ctx.Events.Publish(new HintShown(ctx.Tick, $"The {config.Name} is locked in the {ctx.Lookup.NameOf(lockId)}: {how}{bend}."));
                return;
            }

            lockState.Unlocked = true;
            ctx.RecordPlayerAction(ActionTypes.Unlock, properties: new Dictionary<string, string>
            {
                ["target"] = lockId, ["targetName"] = ctx.Lookup.NameOf(lockId),
            });
            ctx.Events.Publish(new PropUnlocked(ctx.Tick, lockId, false));
        }

        Take(ctx, player, item, pickpocketFrom: null);
    }

    private static void Take(WorldContext ctx, PlayerState player, ItemState item, string? pickpocketFrom)
    {
        var config = ctx.Lookup.Items[item.Id];
        item.CarriedBy = ActorIds.Player;
        player.Inventory.Add(item.Id);
        var props = new Dictionary<string, string>
        {
            ["target"] = item.Id, ["targetName"] = config.Name, ["theftScore"] = WorldContext.Num(config.TheftScore),
        };
        if (pickpocketFrom is not null) props["from"] = pickpocketFrom;
        ctx.RecordPlayerAction(ActionTypes.TakeItem, pickpocketFrom is null ? null : new[] { WellKnownTags.Pickpocket }, props);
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
        if (!prop.ResistsBend) state.Bent = !state.Bent;
        ctx.RecordPlayerAction(ActionTypes.Bend, properties: new Dictionary<string, string>
        {
            ["target"] = prop.Id, ["targetName"] = ctx.Lookup.NameOf(prop.Id),
        });
        if (prop.ResistsBend)
        {
            ctx.Events.Publish(new BendResisted(ctx.Tick, prop.Id));
            return;
        }

        ctx.Events.Publish(new PropBent(ctx.Tick, prop.Id, state.Bent));
        if (prop.BendUnlocks && !state.Unlocked)
        {
            state.Unlocked = true;
            ctx.Events.Publish(new PropUnlocked(ctx.Tick, prop.Id, true));
        }
    }
}
