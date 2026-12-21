using System.Text.Json.Serialization;
using Wdid.Core.Geometry;

namespace Wdid.Core.State;

/// <summary>Mission progress, the respawn checkpoint and the train schedule.</summary>
public sealed class MissionState
{
    public int StepIndex { get; set; }
    public float StepSeconds { get; set; }
    public bool Completed { get; set; }
    public long CompletedTick { get; set; }

    /// <summary>Where the player respawns after a dream collapse (the current step's configured checkpoint tile).</summary>
    public Vec2 Checkpoint { get; set; }
    public List<string> CheckpointInventory { get; set; } = new();

    /// <summary>The role worn when the step began (a collapse puts it back on, or takes it off); null = none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CheckpointRoleId { get; set; }

    /// <summary>Props as they were when the step began (bent, unlocked, used); a collapse puts them back.</summary>
    public List<PropState> CheckpointProps { get; set; } = new();

    /// <summary>Items as they were when the step began (where they lay, whose pocket they were in); a collapse puts them back.</summary>
    public List<ItemState> CheckpointItems { get; set; } = new();

    /// <summary>
    /// Where everyone was when the step began; a collapse puts them back. Null (and left out of saves) when
    /// <c>pressure.collapseReturnsNpcs</c> is off.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<NpcCheckpoint>? CheckpointNpcs { get; set; }

    public bool TrainPresent { get; set; }

    /// <summary>Seconds until the train leaves (when present) or arrives (when absent). Negative = no schedule.</summary>
    public float TrainTimer { get; set; } = -1;
    public int TrainsMissed { get; set; }

    /// <summary>The running schedule (seconds a train waits / until the next one).</summary>
    public float TrainWaitSeconds { get; set; }
    public float TrainNextSeconds { get; set; }
}
