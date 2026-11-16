using Wdid.Core.Config;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;

namespace Wdid.Core.Recording;

/// <summary>
/// For loose replays (a recording replayed under <em>other</em> data, e.g. a balance experiment): replays the same
/// recording under the data it was made with, in lockstep, and reports the first tick where the player's situation differs
/// (position, hiding, layer, mission step or inventory). Up to that tick the recorded inputs still mean what the player meant;
/// after it they are just keystrokes in a different situation, so results past it are not evidence.
/// </summary>
public sealed class ReplayDivergence
{
    /// <summary>Player positions closer than this (tiles) count as the same.</summary>
    public const float PositionTolerance = 0.01f;

    private readonly World _reference;
    private readonly ReplayRunner _runner;

    public ReplayDivergence(GameConfig recordedData, RunRecording recording)
    {
        _reference = ReplayRunner.CreateWorld(recordedData, recording);
        _runner = new ReplayRunner(_reference, recording);
    }

    /// <summary>The tick (after it ran) at which the runs first differed, or null while they agree.</summary>
    public long? DivergedAtTick { get; private set; }

    /// <summary>What differed first.</summary>
    public string? Reason { get; private set; }

    public bool Diverged => DivergedAtTick is not null;

    /// <summary>
    /// Once the reference reached the recording's last tick: how it differs from the recorded end state. Non-empty means the
    /// <em>code</em> changed behaviour since the recording was made, so divergence is measured against today's code with the
    /// recorded data rather than against what the player actually saw. Null while the reference is still running.
    /// </summary>
    public IReadOnlyList<string>? ReferenceDifferences { get; private set; }

    /// <summary>Call after each tick of the loose world: advances the reference by one tick and compares.</summary>
    public void AfterTick(World loose)
    {
        if (_runner.Finished) return;
        _runner.BeforeTick();
        _reference.Tick();
        if (_runner.Finished) ReferenceDifferences = _runner.Verify();
        if (Diverged) return;
        var a = loose.State;
        var b = _reference.State;
        var moved = Vec2.Distance(a.Player.Position, b.Player.Position);
        Reason = moved > PositionTolerance ? $"player position differs by {moved:0.00} tiles"
            : a.Player.Hidden != b.Player.Hidden ? (a.Player.Hidden ? "the player is hidden here but not in the recorded run" : "the player is hidden in the recorded run but not here")
            : a.Layer.Number != b.Layer.Number ? $"the layer differs ({a.Layer.Number} vs {b.Layer.Number})"
            : a.Mission.StepIndex != b.Mission.StepIndex || a.Mission.Completed != b.Mission.Completed ? $"mission step differs ({loose.Context.CurrentStep.Id} vs {_reference.Context.CurrentStep.Id})"
            : !a.Player.Inventory.SequenceEqual(b.Player.Inventory) ? "the inventory differs"
            : null;
        if (Reason is not null) DivergedAtTick = a.Tick;
    }
}
