using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>"hold_item": have <c>item</c> in the inventory (met immediately if it was taken earlier).</summary>
public sealed class HoldItemObjective : IMissionObjective
{
    public const string TypeId = "hold_item";

    public string Type => TypeId;

    public IEnumerable<string> Validate(ObjectiveConfig o, ObjectiveValidation v)
    {
        foreach (var e in v.RequireItem(o.Item)) yield return e;
        if (o.Item is null || v.Config.Level.Items.FirstOrDefault(i => i.Id == o.Item) is not { } item) yield break;
        if (!v.CanGetWithin(item.X, item.Y, v.Config.Balance.Player.InteractRange))
            yield return v.Error($"item '{o.Item}' cannot be reached.");
    }

    /// <summary>In reach of where the item lies (or of its owner's post, or of the prop handing it out).</summary>
    public IEnumerable<GridPos> GoalTiles(ObjectiveConfig o, ObjectiveValidation v)
    {
        var range = v.Config.Balance.Player.InteractRange;
        if (v.Config.Level.Items.FirstOrDefault(i => i.Id == o.Item) is { } item)
            return item.CarriedBy is { } owner && v.Npc(owner) is { } npc
                ? v.ReachableTilesWithin(npc.X, npc.Y, range)
                : v.ReachableTilesWithin(item.X, item.Y, range);
        return v.Config.Level.Props.FirstOrDefault(p => p.GivesItem == o.Item) is { } prop
            ? v.ReachableTilesWithin(prop.X, prop.Y, range)
            : Array.Empty<GridPos>();
    }

    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events)
    {
    }

    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o) => ctx.State.Player.Inventory.Contains(o.Item!);

    public string? PriorityInteractionTarget(ObjectiveConfig o) => null;
}
