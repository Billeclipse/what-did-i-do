using System.Globalization;
using Wdid.Core.Layers;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;

namespace Wdid.SimRunner;

/// <summary>Prints the end-of-run level summary and the balance metrics used for tuning.</summary>
internal static class SummaryPrinter
{
    public static void Print(World world, double? firstHostileSeconds, TextWriter output)
    {
        var s = world.State;
        var summary = LevelSummaryBuilder.Build(world.Config, s.Log, s.Tick);
        string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        output.WriteLine($"== end: t={F(world.TimeSeconds)}s, mission {(s.Mission.Completed ? "COMPLETE" : $"stopped at step '{world.Context.CurrentStep.Id}'")}");
        output.WriteLine($"   first hostile: {(firstHostileSeconds is { } h ? F(h) + "s" : "never")}, hostile episodes: {summary.HostileEpisodes}, " +
                         $"collapses: {summary.DreamCollapses}, trains missed: {s.Mission.TrainsMissed}");
        output.WriteLine($"   anomalies: {summary.Anomalies} ({summary.NoticedAnomalies} noticed), strangest: {summary.Strangest?.Reason ?? "-"}");
        output.WriteLine($"   hidden: {F(summary.SecondsHidden)}s in {summary.TimesHidden} spot(s), mini-games won/failed: {summary.MiniGamesWon}/{summary.MiniGamesFailed}");
        output.WriteLine($"   replay judgement: {summary.Replay.Results.Count} findings, strongest: {summary.Replay.Strongest?.Reason ?? "-"}");
        if (Roles(summary) is { } roles) output.WriteLine($"   {roles}");
        if (world.LayerCount == 1) return;

        // One line per stay in a layer: the numbers above are the whole run's, these are each layer's own.
        var stays = LayerReport.Stays(world);
        foreach (var stay in stays)
        {
            var how = stay.Outcome switch
            {
                LayerOutcome.Completed => $"completed in {F(stay.Seconds)}s",
                LayerOutcome.KickedOut => $"THROWN OUT after {F(stay.Seconds)}s",
                _ => $"in progress after {F(stay.Seconds)}s",
            };
            var l = stay.Summary;
            output.WriteLine($"   layer {stay.Layer} ({stay.Name}): {how}, first hostile {(stay.FirstHostileSeconds is { } f ? F(f) + "s" : "never")}, " +
                             $"hostile episodes {l.HostileEpisodes}, collapses {l.DreamCollapses}, anomalies {l.Anomalies} ({l.NoticedAnomalies} noticed)");
            var start = world.LoadedConfig.Layers is null ? "" :
                $"started {(stay.Carry is null ? "plain" : $"after '{stay.Carry}'")} with {LayerComposer.Compose(world.LoadedConfig, stay.Layer, stay.Carry).Level.Npcs.Count} projections; ";
            if (Roles(l) is { } stayRoles) output.WriteLine($"      {stayRoles}");
            if (stay.Verdict is { } v)
                output.WriteLine($"      {start}verdict{(stay.Outcome == LayerOutcome.InProgress ? " so far" : "")}: {v.Tier.Title} ({v.Tier.Id}, {v.Score.ToString("0.00", CultureInfo.InvariantCulture)})");
        }

        if (world.DreamWon && LayerReport.Overall(world, stays) is { } overall)
            output.WriteLine($"   THE DREAM IS WON — overall verdict: {overall.Tier.Title} ({overall.Tier.Id}, {overall.Score.ToString("0.00", CultureInfo.InvariantCulture)})");
    }

    /// <summary>"roles worn: waiter, duties served/missed: 2/1" — null for a run without roles (its output stays as it was).</summary>
    private static string? Roles(LevelSummary s) =>
        s.RolesWorn.Count == 0 && s.DutiesServed + s.DutiesMissed == 0 ? null
            : $"roles worn: {(s.RolesWorn.Count == 0 ? "-" : string.Join(", ", s.RolesWorn))}, duties served/missed: {s.DutiesServed}/{s.DutiesMissed}";
}
