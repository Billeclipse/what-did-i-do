using Wdid.Core.Simulation;

namespace Wdid.Core.Recording;

/// <summary>
/// Feeds a <see cref="RunRecording"/> back into a fresh <see cref="World"/> created with the recording's seed: call
/// <see cref="BeforeTick"/> before each <c>World.Tick()</c> until <see cref="Finished"/>, then <see cref="Verify"/>.
/// </summary>
public sealed class ReplayRunner
{
    private readonly World _world;
    private readonly RunRecording _recording;
    private int _next;

    public ReplayRunner(World world, RunRecording recording)
    {
        if (world.State.Tick != 0) throw new InvalidOperationException("A replay must start from a fresh world.");
        _world = world;
        _recording = recording;
    }

    /// <summary>True once the world reached the tick the recording was saved at.</summary>
    public bool Finished => _world.State.Tick >= _recording.Summary.FinalTick;

    /// <summary>
    /// True when the replay has nothing more to show: the recording's last tick was reached, or the mission is finished
    /// and no recorded descent is still to come (a loose replay can finish earlier than the recorded run did).
    /// </summary>
    public bool Done => Finished || (_world.State.Mission.Completed && !HasDescentAhead);

    private bool HasDescentAhead
    {
        get
        {
            var commands = _recording.Commands;
            for (var i = _next; i < commands.Count; i++)
                if (commands[i].Command is Commands.DescendCommand) return true;
            return false;
        }
    }

    /// <summary>Enqueues the commands recorded for the coming tick, in their original order.</summary>
    public void BeforeTick()
    {
        var commands = _recording.Commands;
        while (_next < commands.Count && commands[_next].Tick <= _world.State.Tick)
        {
            if (commands[_next].Tick < _world.State.Tick)
                throw new InvalidDataException($"Recorded commands are out of order at tick {commands[_next].Tick}.");
            _world.Enqueue(commands[_next].Command);
            _next++;
        }
    }

    /// <summary>Differences between the replayed world and the recorded summary (empty = the run was reproduced exactly).</summary>
    public IReadOnlyList<string> Verify()
    {
        var diffs = RunSummary.Of(_world).DifferencesTo(_recording.Summary).ToList();
        if (_next < _recording.Commands.Count) diffs.Add($"{_recording.Commands.Count - _next} recorded command(s) were never replayed");
        return diffs;
    }

    /// <summary>
    /// For a replay that did not match: "recorded on build X, running Y" when the recording was made by another build
    /// (code changes are the other usual reason a run is not reproduced), else null.
    /// </summary>
    public static string? BuildDifference(RunRecording recording, string runningBuild)
    {
        if (recording.Build == runningBuild && runningBuild.Length > 0) return null;
        var recorded = recording.Build.Length == 0 ? "an unknown build (the recording predates build ids)" : $"build {BuildInfo.Short(recording.Build)}";
        return $"recorded on {recorded}, running {BuildInfo.Short(runningBuild)}";
    }

    /// <summary>Creates the world a recording needs and checks the data version.</summary>
    public static World CreateWorld(Wdid.Core.Config.GameConfig config, RunRecording recording, Wdid.Core.Events.IEventBus? events = null)
    {
        if (recording.DataVersion != config.DataVersion)
            throw new InvalidDataException(
                $"The recording was made with data version {recording.DataVersion}, but the loaded data is {config.DataVersion}; it would not replay the same run.");
        return World.CreateNew(config, recording.Seed, events, startLayer: recording.StartLayer, startCarry: recording.StartCarry);
    }

    /// <summary>
    /// Creates a world for a loose replay: the recording's seed under <paramref name="config"/>, whatever data version the
    /// recording was made with (pair it with <see cref="ReplayDivergence"/> to know how far the result means anything).
    /// </summary>
    public static World CreateLooseWorld(Wdid.Core.Config.GameConfig config, RunRecording recording, Wdid.Core.Events.IEventBus? events = null) =>
        World.CreateNew(config, recording.Seed, events, startLayer: recording.StartLayer, startCarry: recording.StartCarry);
}
