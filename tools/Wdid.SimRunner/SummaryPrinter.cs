using Wdid.Core.Simulation;

namespace Wdid.SimRunner;

/// <summary>Prints the end-of-run state.</summary>
internal static class SummaryPrinter
{
    public static void Print(World world, TextWriter output)
    {
        var s = world.State;
        output.WriteLine($"== end: t={world.TimeSeconds:0.0}s mission {(s.Mission.Completed ? "COMPLETE" : $"at step {world.Context.CurrentStep.Id}")}, " +
                         $"log records={s.Log.Count}");
    }
}
