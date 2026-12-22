using Wdid.Core.Commands;
using Wdid.Core.Simulation;

namespace Wdid.Core.Recording;

/// <summary>
/// Collects every command a <see cref="World"/> receives, with its tick, from the first tick on. Attach it with
/// <see cref="World.Recorder"/> before the first tick; it allocates only when a command arrives, never per frame.
/// </summary>
public sealed class CommandRecorder
{
    private readonly List<RecordedCommand> _commands = new();

    public CommandRecorder(ulong seed, int startLayer = 1, string? startCarry = null)
    {
        Seed = seed;
        StartLayer = startLayer;
        StartCarry = startCarry;
    }

    /// <summary>The verdict carry the start layer was played under, or null.</summary>
    public string? StartCarry { get; }

    public ulong Seed { get; }

    /// <summary>The layer the recorded run started in (1-based).</summary>
    public int StartLayer { get; }

    public IReadOnlyList<RecordedCommand> Commands => _commands;

    /// <summary>Called by <see cref="World.Enqueue"/>.</summary>
    public void Record(long tick, ICommand command) => _commands.Add(new RecordedCommand(tick, command));

    /// <summary>The recording so far, with a summary of where <paramref name="world"/> stands now.</summary>
    public RunRecording ToRecording(World world, string recordedAt = "") => new()
    {
        Seed = Seed,
        StartLayer = StartLayer,
        StartCarry = StartCarry,
        DataVersion = world.Config.DataVersion,
        RecordedAt = recordedAt,
        Build = BuildInfo.Id,
        Commands = _commands.ToList(),
        Summary = RunSummary.Of(world),
    };
}
