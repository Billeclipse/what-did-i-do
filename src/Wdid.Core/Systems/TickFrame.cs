using Wdid.Core.Judging;
using Wdid.Judgment;

namespace Wdid.Core.Systems;

/// <summary>
/// Scratch data passed between systems within a single tick (new actions, anomalies, interactions).
/// Cleared at the start of every tick and never saved: anything that must persist goes into <c>WorldState</c>.
/// </summary>
public sealed class TickFrame
{
    /// <summary>Player actions recorded this tick, waiting to be judged.</summary>
    public List<ActionRecord> NewActions { get; } = new();

    /// <summary>NPC id → how strongly it sees the player this tick (0 = not at all). Filled by perception.</summary>
    public Dictionary<string, float> SightOfPlayer { get; } = new();

    /// <summary>Anomalies produced by norm evaluation this tick.</summary>
    public List<Anomaly> Anomalies { get; } = new();

    /// <summary>Ids of props/NPCs the player interacted with this tick.</summary>
    public List<string> Interactions { get; } = new();

    /// <summary>The player pressed "hide" this tick.</summary>
    public bool HideRequested { get; set; }

    /// <summary>Mini-game inputs received this tick.</summary>
    public List<MiniGames.MiniGameInput> MiniGameInputs { get; } = new();

    public void Clear()
    {
        NewActions.Clear();
        SightOfPlayer.Clear();
        Anomalies.Clear();
        Interactions.Clear();
        HideRequested = false;
        MiniGameInputs.Clear();
    }
}
