using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>"reach_zone": stand in <c>zone</c>, optionally while holding <c>item</c>.</summary>
public sealed class ReachZoneObjective : IMissionObjective
{
    public const string TypeId = "reach_zone";

    public string Type => TypeId;

    public IEnumerable<string> Validate(ObjectiveConfig o, ObjectiveValidation v)
    {
        if (o.Outside.Count == 0)
            foreach (var e in v.RequireReachableZone(o.Zone)) yield return e;
        else if (o.Zone is not null) yield return v.Error("has both objective.zone and objective.outside.");
        foreach (var zone in o.Outside.Where(z => v.Zone(z) is null)) yield return v.Error($"uses unknown zone '{zone}'.");
        if (o.Item is not null)
            foreach (var e in v.RequireItem(o.Item)) yield return e;
    }

    public IEnumerable<GridPos> GoalTiles(ObjectiveConfig o, ObjectiveValidation v) =>
        o.Outside.Count == 0 ? v.ReachableZoneTiles(o.Zone) : v.Config.Level.Zones.Where(z => !o.Outside.Contains(z.Id)).SelectMany(z => v.ReachableZoneTiles(z.Id));

    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events)
    {
    }

    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o)
    {
        var p = ctx.State.Player;
        var there = o.Outside.Count == 0 ? p.ZoneId == o.Zone : p.ZoneId is { } zone && !o.Outside.Contains(zone);
        return there && (o.Item is null || p.Inventory.Contains(o.Item));
    }

    public string? PriorityInteractionTarget(ObjectiveConfig o) => null;
}
