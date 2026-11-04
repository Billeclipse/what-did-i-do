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
        foreach (var e in v.RequireReachableZone(o.Zone)) yield return e;
        if (o.Item is not null)
            foreach (var e in v.RequireItem(o.Item)) yield return e;
    }

    public IEnumerable<GridPos> GoalTiles(ObjectiveConfig o, ObjectiveValidation v) => v.ReachableZoneTiles(o.Zone);

    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events)
    {
    }

    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o)
    {
        var p = ctx.State.Player;
        return p.ZoneId == o.Zone && (o.Item is null || p.Inventory.Contains(o.Item));
    }

    public string? PriorityInteractionTarget(ObjectiveConfig o) => null;
}
