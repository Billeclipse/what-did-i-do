using Wdid.Judgment;

namespace Wdid.Core.State;

/// <summary>
/// The complete dynamic state of a run. Everything needed to continue a simulation exactly lives here,
/// and it round-trips through System.Text.Json (the base for save/load).
/// </summary>
public sealed class WorldState
{
    public long Tick { get; set; }
    public ulong RngState { get; set; }
    public PlayerState Player { get; set; } = new();
    public List<NpcState> Npcs { get; set; } = new();
    public List<ItemState> Items { get; set; } = new();
    public List<PropState> Props { get; set; } = new();
    public MissionState Mission { get; set; } = new();
    public DreamState Dream { get; set; } = new();
    public MiniGameSessionState MiniGames { get; set; } = new();
    public ActionLog Log { get; set; } = new();
    public long NextAnomalyId { get; set; } = 1;

    /// <summary>Simulation time in seconds.</summary>
    public double TimeSeconds(float tickSeconds) => Tick * (double)tickSeconds;
}
