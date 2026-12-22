using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Computes Dream Tension (0..100) from NPC suspicion (average and strongest), the number of hostile NPCs and the
/// pressure left by attacks. The presentation uses it for distortion; reaching the maximum collapses the dream (M4).
/// </summary>
public sealed class TensionSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var cfg = ctx.Balance.Tension;
        var dream = ctx.State.Dream;
        dream.AttackPressure = MathF.Max(0, dream.AttackPressure - (cfg.PressureDecayPerSecond * ctx.Dt));
        dream.Tension = Compute(ctx);
        if (dream.Tension >= cfg.CollapseAt) DreamCollapse.Apply(ctx);
    }

    /// <summary>Tension for the current state (pure).</summary>
    public static float Compute(WorldContext ctx)
    {
        var cfg = ctx.Balance.Tension;
        var npcs = ctx.State.Everyone.Where(n => !ctx.Lookup.Npcs[n.Id].Contact).ToList();
        if (npcs.Count == 0) return Math.Clamp(ctx.State.Dream.AttackPressure, 0, 100);
        var average = npcs.Average(n => n.Suspicion);
        var max = npcs.Max(n => n.Suspicion);
        var hostile = npcs.Count(n => n.Mood == NpcMood.Hostile);
        var tension = (average * cfg.AverageSuspicionWeight) + (max * cfg.MaxSuspicionWeight) +
                      (hostile * cfg.HostileBonus) + ctx.State.Dream.AttackPressure;
        return Math.Clamp(tension, 0f, 100f);
    }
}
