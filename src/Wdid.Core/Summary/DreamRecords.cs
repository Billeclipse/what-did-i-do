using System.Text.Json;
using Wdid.Core.Config;

namespace Wdid.Core.Summary;

/// <summary>
/// The player's best results across runs, per layer and for the whole dream. Only the content: where it is kept is the
/// game's business. Reading never fails, because a file a player can break must not break the game.
/// </summary>
public sealed record DreamRecords
{
    public static DreamRecords Empty { get; } = new();

    public BestResult? Overall { get; init; }

    /// <summary>By layer number.</summary>
    public IReadOnlyDictionary<int, BestResult> Layers { get; init; } = new Dictionary<int, BestResult>();

    /// <summary>
    /// Reads saved records. <paramref name="intact"/> is false when the text is not what <see cref="ToJson"/> writes;
    /// entries that make no sense (a time of zero, no result at all) are dropped either way.
    /// </summary>
    public static DreamRecords Parse(string? text, out bool intact)
    {
        intact = false;
        if (string.IsNullOrWhiteSpace(text)) return Empty;
        try
        {
            if (JsonSerializer.Deserialize<DreamRecords>(text, WdidJson.CreateOptions()) is not { } read) return Empty;
            var layers = read.Layers ?? Empty.Layers;
            var kept = layers.Where(l => l.Key > 0 && IsSound(l.Value)).ToDictionary(l => l.Key, l => l.Value);
            intact = kept.Count == layers.Count && (read.Overall is null || IsSound(read.Overall));
            return new DreamRecords { Overall = IsSound(read.Overall) ? read.Overall : null, Layers = kept };
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, WdidJson.CreateOptions(indented: true));

    /// <summary>The records after finishing <paramref name="layer"/> like this, and what was new about it.</summary>
    public (DreamRecords Records, NewBest New) WithLayer(VerdictsConfig? verdicts, int layer, double seconds, string? verdict)
    {
        var (best, isNew) = Better(verdicts, Layers.GetValueOrDefault(layer), seconds, verdict);
        return (this with { Layers = new Dictionary<int, BestResult>(Layers) { [layer] = best } }, isNew);
    }

    /// <summary>The records after getting out of the whole dream like this, and what was new about it.</summary>
    public (DreamRecords Records, NewBest New) WithOverall(VerdictsConfig? verdicts, double seconds, string? verdict)
    {
        var (best, isNew) = Better(verdicts, Overall, seconds, verdict);
        return (this with { Overall = best }, isNew);
    }

    private static (BestResult Best, NewBest New) Better(VerdictsConfig? verdicts, BestResult? old, double seconds, string? verdict)
    {
        // A tier the data no longer has ranks last, so it is replaced by any that exists.
        int Rank(string? tier) => verdicts?.Tiers.ToList().FindIndex(t => t.Id == tier) is >= 0 and var i ? i : int.MaxValue;
        if (old is null) return (new BestResult(seconds, Rank(verdict) < int.MaxValue ? verdict : null), new NewBest(false, false, First: true));
        var isNew = new NewBest(seconds < old.Seconds, Rank(verdict) < Rank(old.Verdict));
        return (new BestResult(isNew.Time ? seconds : old.Seconds, isNew.Verdict ? verdict : old.Verdict), isNew);
    }

    private static bool IsSound(BestResult? result) => result is { Seconds: > 0 } && double.IsFinite(result.Seconds);
}
