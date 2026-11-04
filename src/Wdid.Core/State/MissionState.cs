using Wdid.Core.Geometry;

namespace Wdid.Core.State;

/// <summary>Mission progress, the respawn checkpoint and the train schedule.</summary>
public sealed class MissionState
{
    public int StepIndex { get; set; }
    public float StepSeconds { get; set; }
    public bool Completed { get; set; }
    public long CompletedTick { get; set; }

    /// <summary>Where the player respawns after a dream collapse (position at the start of the current step).</summary>
    public Vec2 Checkpoint { get; set; }
    public List<string> CheckpointInventory { get; set; } = new();

    public bool TrainPresent { get; set; }

    /// <summary>Seconds until the train leaves (when present) or arrives (when absent). Negative = no schedule.</summary>
    public float TrainTimer { get; set; } = -1;
    public int TrainsMissed { get; set; }

    /// <summary>The running schedule (seconds a train waits / until the next one).</summary>
    public float TrainWaitSeconds { get; set; }
    public float TrainNextSeconds { get; set; }
}
