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
        if (world.LayerCount == 1) return;

        // One line per stay in a layer: the numbers above are the whole run's, these are each layer's own.
        foreach (var stay in LayerReport.Stays(world))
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
        }
    }
}
