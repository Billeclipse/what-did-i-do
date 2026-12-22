namespace Wdid.Core.Config;

/// <summary>
/// All tunable numbers of the simulation, grouped by system. Kept in <c>balance.json</c> so tuning never needs a recompile.
/// </summary>
public sealed record BalanceConfig
{
    public required SimulationConfig Simulation { get; init; }
    public required PlayerConfig Player { get; init; }
    public required NpcMovementConfig Npc { get; init; }
    public required CollisionConfig Collision { get; init; }
    public required ActionSamplingConfig Actions { get; init; }
    public required PerceptionConfig Perception { get; init; }
    public required SuspicionConfig Suspicion { get; init; }
    public required NpcStateConfig States { get; init; }
    public required TensionConfig Tension { get; init; }
    public required HidingConfig Hiding { get; init; }
    public required CalmingConfig Calming { get; init; }
    public required MiniGamesConfig MiniGames { get; init; }

    /// <summary>What a chase costs; absent in data from before milestone P1 (all rules off).</summary>
    public PressureConfig Pressure { get; init; } = new();
}
