namespace Wdid.Core.Systems;

/// <summary>
/// Decides what each Projection does this tick (routine, watch, follow, chase, search) and sets its path/speed.
/// M2: routines only; the state machine arrives in M4.
/// </summary>
public sealed class NpcBehaviourSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        foreach (var npc in ctx.State.Npcs) RoutineBehaviour.Update(ctx, npc);
    }
}
