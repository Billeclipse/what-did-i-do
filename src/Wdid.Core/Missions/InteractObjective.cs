using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>"interact": use prop or NPC <c>target</c> (e.g. order at the counter).</summary>
public sealed class InteractObjective : IMissionObjective
{
    public const string TypeId = "interact";

    public string Type => TypeId;

    public IEnumerable<string> Validate(ObjectiveConfig o, ObjectiveValidation v)
    {
        if (string.IsNullOrEmpty(o.Target))
        {
            yield return v.Error("needs objective.target.");
            yield break;
        }

        var range = v.Config.Balance.Player.InteractRange;
        if (v.Prop(o.Target) is { } prop)
        {
            if (prop.Interaction is null) yield return v.Error($"targets prop '{o.Target}', which has no interaction.");
            if (!v.CanGetWithin(prop.X, prop.Y, range)) yield return v.Error($"prop '{o.Target}' cannot be reached.");
        }
        else if (v.Npc(o.Target) is { } npc)
        {
            if (!v.CanGetWithin(npc.X, npc.Y, range)) yield return v.Error($"NPC '{o.Target}' cannot be reached.");
        }
        else
        {
            yield return v.Error($"targets unknown '{o.Target}'.");
        }
    }

    public IEnumerable<GridPos> GoalTiles(ObjectiveConfig o, ObjectiveValidation v)
    {
        var range = v.Config.Balance.Player.InteractRange;
        if (o.Target is null) return Array.Empty<GridPos>();
        if (v.Prop(o.Target) is { } prop) return v.ReachableTilesWithin(prop.X, prop.Y, range);
        return v.Npc(o.Target) is { } npc ? v.ReachableTilesWithin(npc.X, npc.Y, range) : Array.Empty<GridPos>();
    }

    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events)
    {
    }

    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o) => ctx.Frame.Interactions.Contains(o.Target!);

    public string? PriorityInteractionTarget(ObjectiveConfig o) => null;
}
