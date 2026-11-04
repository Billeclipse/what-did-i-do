using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Missions;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Tests.Support;

/// <summary>Test-only objective that is never met, so tests on small maps never accidentally finish their mission.</summary>
public sealed class NeverObjective : IMissionObjective
{
    public const string TypeId = "never";

    public string Type => TypeId;
    public IEnumerable<string> Validate(ObjectiveConfig objective, ObjectiveValidation validation) => Array.Empty<string>();
    public void OnStart(ObjectiveConfig objective, MissionState mission, long tick, IEventBus? events) { }
    public void Tick(WorldContext ctx, ObjectiveConfig objective) { }
    public bool IsMet(WorldContext ctx, ObjectiveConfig objective) => false;
    public string? PriorityInteractionTarget(ObjectiveConfig objective) => null;
}
