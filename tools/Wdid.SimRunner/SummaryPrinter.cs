using System.Globalization;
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
    }
}
