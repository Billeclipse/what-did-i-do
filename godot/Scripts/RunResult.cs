using Wdid.Core.Config;
using Wdid.Core.Layers;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;
using Wdid.Judgment;

namespace Wdid.Presentation;

/// <summary>Everything <see cref="SummaryView"/> puts on the screen after a layer, or after the last one.</summary>
public sealed record RunResult
{
    public required string MissionName { get; init; }

    /// <summary>The stay that was just finished.</summary>
    public required LayerStay Stay { get; init; }
    public required int LayerCount { get; init; }

    /// <summary>Which bests each layer finished in this run has beaten.</summary>
    public required IReadOnlyDictionary<int, NewBest> NewBests { get; init; }

    /// <summary>The tier ids from the mildest to the worst (they pick the stamp's colour).</summary>
    public required IReadOnlyList<string> Tiers { get; init; }

    /// <summary>Names for the roles worn, or null when the dream has none.</summary>
    public RolesConfig? Roles { get; init; }

    /// <summary>The layer below, or null when the dream is won.</summary>
    public string? NextLayerName { get; init; }

    /// <summary>What this verdict does to the layer below.</summary>
    public VerdictCarryConfig? Carry { get; init; }

    // Only when the dream is won:

    /// <summary>Every stay of the run, oldest first.</summary>
    public IReadOnlyList<LayerStay>? Descent { get; init; }
    public Verdict? Overall { get; init; }
    public double TotalSeconds { get; init; }
    public NewBest NewOverall { get; init; }
    public TitleConfig? Title { get; init; }
    public string? Goal { get; init; }

    public bool Won => Descent is not null;

    /// <summary>
    /// What the screen after the layer just finished says, and <paramref name="records"/> with it entered. The verdict is
    /// the one the descent will carry: both are judged from this stay's part of the log. <paramref name="newBests"/>
    /// collects the run's new bests, layer by layer.
    /// </summary>
    public static (RunResult Result, DreamRecords Records) Of(World world, DreamRecords records, Dictionary<int, NewBest> newBests)
    {
        var (config, verdicts) = (world.LoadedConfig, world.LoadedConfig.Verdicts);
        var layer = world.State.Layer.Number;
        var stays = world.DreamWon ? LayerReport.Stays(world) : null;
        var stay = stays?[^1] ?? LayerReport.Current(world);
        (records, newBests[layer]) = records.WithLayer(verdicts, layer, stay.Seconds, stay.Verdict?.Tier.Id);
        var result = new RunResult
        {
            MissionName = world.Config.Mission.Name, Stay = stay, LayerCount = world.LayerCount, NewBests = newBests,
            Tiers = verdicts?.Tiers.Select(t => t.Id).ToList() ?? new List<string>(), Roles = world.Config.Roles,
            NextLayerName = world.CanDescend ? LayerComposer.Layer(config, layer + 1)?.Name : null,
            Carry = world.CanDescend ? LayerComposer.CarryOf(config, layer + 1, stay.Verdict?.Tier.Id) : null,
        };
        if (stays is null) return (result, records);

        var overall = LayerReport.Overall(world, stays);
        var stats = RunStats.Of(stays, world.State.Log);
        (records, var newOverall) = records.WithOverall(verdicts, stats["seconds"], overall?.Tier.Id);
        return (result with
        {
            Descent = stays, Overall = overall, TotalSeconds = stats["seconds"], NewOverall = newOverall,
            Title = RunWords.TitleFor(config, stats), Goal = RunWords.NextGoal(config, records.Overall),
        }, records);
    }
}
