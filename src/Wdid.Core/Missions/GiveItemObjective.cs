using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>"give_item": interact with the contact NPC <c>target</c> while holding <c>item</c>; the item is handed over.</summary>
public sealed class GiveItemObjective : IMissionObjective
{
    public const string TypeId = "give_item";

    public string Type => TypeId;

    public IEnumerable<string> Validate(ObjectiveConfig o, ObjectiveValidation v)
    {
        foreach (var e in v.RequireItem(o.Item)) yield return e;
        if (string.IsNullOrEmpty(o.Target))
        {
            yield return v.Error("needs objective.target.");
            yield break;
        }

        if (v.Npc(o.Target) is not { } npc) yield return v.Error($"gives to unknown NPC '{o.Target}'.");
        else if (!npc.Contact) yield return v.Error($"gives to '{o.Target}', who is not a contact (contact: true).");
        else if (!v.CanGetWithin(npc.X, npc.Y, v.Config.Balance.Player.InteractRange)) yield return v.Error($"contact '{o.Target}' cannot be reached.");
    }

    public IEnumerable<GridPos> GoalTiles(ObjectiveConfig o, ObjectiveValidation v) =>
        o.Target is not null && v.Npc(o.Target) is { } npc
            ? v.ReachableTilesWithin(npc.X, npc.Y, v.Config.Balance.Player.InteractRange)
            : Array.Empty<GridPos>();

    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events)
    {
    }

    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o)
    {
        var p = ctx.State.Player;
        if (!ctx.Frame.Interactions.Contains(o.Target!) || !p.Inventory.Contains(o.Item!)) return false;
        p.Inventory.Remove(o.Item!);
        var item = ctx.State.Items.FirstOrDefault(i => i.Id == o.Item);
        if (item is not null)
        {
            item.CarriedBy = o.Target;
            item.Delivered = true;
        }

        ctx.RecordPlayerAction(ActionTypes.GiveItem, properties: new Dictionary<string, string>
        {
            ["target"] = o.Target!, ["targetName"] = ctx.Lookup.NameOf(o.Target!), ["item"] = o.Item!,
        });
        return true;
    }

    public string? PriorityInteractionTarget(ObjectiveConfig o) => o.Target;
}
