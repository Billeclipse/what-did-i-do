using System.Security.Cryptography;
using System.Text;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;

namespace Wdid.Core.Recording;

/// <summary>
/// Where a run stood when it was saved. A replay must end in exactly this state: same tick, same state hash, same
/// counters (the counters make a mismatch readable; the hash makes the check exact).
/// </summary>
public sealed record RunSummary
{
    public required long FinalTick { get; init; }

    /// <summary>First 16 hex digits of SHA-256 over the serialized <c>WorldState</c>.</summary>
    public required string StateHash { get; init; }
    public required string StepId { get; init; }
    public required bool MissionCompleted { get; init; }
    public required int Anomalies { get; init; }
    public required int NoticedAnomalies { get; init; }
    public required int HostileEpisodes { get; init; }
    public required int Collapses { get; init; }

    /// <summary>The layer the run stood in (1-based). Recordings from before layers existed have none: layer 1.</summary>
    public int Layer { get; init; } = 1;

    public static RunSummary Of(World world)
    {
        var s = world.State;
        var summary = LevelSummaryBuilder.Build(world.Config, s.Log, s.Tick);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(WorldStateSerializer.Serialize(s)));
        return new RunSummary
        {
            FinalTick = s.Tick,
            StateHash = Convert.ToHexString(hash)[..16].ToLowerInvariant(),
            StepId = s.Mission.Completed ? "(complete)" : world.Context.CurrentStep.Id,
            MissionCompleted = s.Mission.Completed,
            Anomalies = summary.Anomalies,
            NoticedAnomalies = summary.NoticedAnomalies,
            HostileEpisodes = s.Dream.HostileEpisodes,
            Collapses = s.Dream.Collapses,
            Layer = s.Layer.Number,
        };
    }

    /// <summary>Readable differences to <paramref name="expected"/> (empty = identical).</summary>
    public IReadOnlyList<string> DifferencesTo(RunSummary expected)
    {
        var diffs = new List<string>();
        void Check<T>(string name, T actual, T wanted)
        {
            if (!EqualityComparer<T>.Default.Equals(actual, wanted)) diffs.Add($"{name}: replay {actual}, recorded {wanted}");
        }

        Check("final tick", FinalTick, expected.FinalTick);
        Check("layer", Layer, expected.Layer);
        Check("step", StepId, expected.StepId);
        Check("mission completed", MissionCompleted, expected.MissionCompleted);
        Check("anomalies", Anomalies, expected.Anomalies);
        Check("noticed anomalies", NoticedAnomalies, expected.NoticedAnomalies);
        Check("hostile episodes", HostileEpisodes, expected.HostileEpisodes);
        Check("collapses", Collapses, expected.Collapses);
        Check("state hash", StateHash, expected.StateHash);
        return diffs;
    }
}
