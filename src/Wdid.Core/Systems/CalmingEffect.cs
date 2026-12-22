using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// What a won calm-down mini-game does to the dream: every Projection forgets some suspicion, attack pressure eases,
/// and after enough wins in one hiding session the hostile ones give up the chase (→ Searching, then Calming as
/// suspicion keeps falling).
/// </summary>
public static class CalmingEffect
{
    public static void Apply(WorldContext ctx)
    {
        var cfg = ctx.Balance.Calming;
        foreach (var npc in ctx.State.Everyone) npc.Suspicion = MathF.Max(0, npc.Suspicion - cfg.SuspicionReliefPerSuccess);
        ctx.State.Dream.AttackPressure = MathF.Max(0, ctx.State.Dream.AttackPressure - cfg.PressureReliefPerSuccess);
        if (ctx.State.MiniGames.SessionSuccesses < cfg.SuccessesToStopChase) return;
        foreach (var npc in ctx.State.Npcs.Where(n => n.Mood == NpcMood.Hostile))
            NpcBehaviourSystem.ChangeMood(ctx, npc, NpcMood.Searching);
    }
}
