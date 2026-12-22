using System.Text.Json.Serialization;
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

    /// <summary>
    /// Projections who ride the train while it is away: they live on, but outside the world, so nothing sees, hears or
    /// bumps into them. Null (and left out of saves) while nobody is.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<NpcState>? Riding { get; set; }

    /// <summary>The whole town: the Projections in the world and the ones riding the train.</summary>
    [JsonIgnore]
    public IEnumerable<NpcState> Everyone => Riding is null ? Npcs : Npcs.Concat(Riding);
    public List<ItemState> Items { get; set; } = new();
    public List<PropState> Props { get; set; } = new();
    public MissionState Mission { get; set; } = new();
    public DreamState Dream { get; set; } = new();
    public MiniGameSessionState MiniGames { get; set; } = new();
    public ActionLog Log { get; set; } = new();
    public long NextAnomalyId { get; set; } = 1;

    /// <summary>Which layer of the dream this is and the stays before it.</summary>
    [JsonIgnore]
    public LayerState Layer { get; set; } = new();

    /// <summary>
    /// <see cref="Layer"/> as it is saved: left out while pristine, so the saved state (and with it the state hash in
    /// recordings) of a run that never left the first layer is what it was before layers existed.
    /// </summary>
    [JsonPropertyName("layer")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LayerState? SavedLayer
    {
        get => Layer.IsPristine ? null : Layer;
        set => Layer = value ?? new LayerState();
    }

    /// <summary>Simulation time in seconds.</summary>
    public double TimeSeconds(float tickSeconds) => Tick * (double)tickSeconds;
}
