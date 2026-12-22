using Wdid.Core.Geometry;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Daily routine of a calm Projection: walk to the next routine tile, do the activity there for a while, repeat.
/// A hunter's round also searches hiding spots.
/// </summary>
public static class RoutineBehaviour
{
    public static void Update(WorldContext ctx, NpcState npc)
    {
        var config = ctx.Lookup.Npcs[npc.Id];
        var step = config.Routine[npc.RoutineIndex % config.Routine.Count];
        if (npc.Waiting)
        {
            npc.Speed = 0;
            npc.WaitRemaining -= ctx.Dt;
            if (npc.WaitRemaining > 0) return;
            npc.Waiting = false;
            // From beside the spot only: a hunter whose way there was blocked waits where it stands and sees nothing.
            if (step.Inspect is { } spot && Vec2.Distance(npc.Position, new GridPos(step.X, step.Y).Center) < 0.5f && SearchBehaviour.Find(ctx, npc, spot)) return;
            npc.RoutineIndex = (npc.RoutineIndex + 1) % config.Routine.Count;
            npc.PathGoal = null;
            step = config.Routine[npc.RoutineIndex];
        }

        var goal = new GridPos(step.X, step.Y);
        if (npc.PathGoal != goal) NpcNavigator.SetPath(ctx, npc, goal, config.Staff);
        if (!npc.HasPath)
        {
            npc.Waiting = true;
            npc.WaitRemaining = step.Wait;
            npc.Activity = step.Activity;
            npc.Speed = 0;
            var face = new Vec2(step.FaceX, step.FaceY);
            if (!face.IsZero) npc.Facing = face.Normalized();
            return;
        }

        npc.Activity = "walk";
        npc.Speed = config.WalkSpeed;
    }

    /// <summary>Makes the NPC re-plan its current routine leg (after being distracted).</summary>
    public static void Resume(NpcState npc)
    {
        npc.Waiting = false;
        npc.PathGoal = null;
        npc.Path.Clear();
        npc.PathIndex = 0;
        npc.DirectTarget = null;
        npc.ApproachTargetTile = null;
    }
}
