using Wdid.Core.Judging;
using Wdid.Judgment;

namespace Wdid.Core.Systems;

/// <summary>
/// Scratch data passed between systems within a single tick (new actions, anomalies, interactions).
/// Cleared at the start of every tick and never saved: anything that must persist goes into <c>WorldState</c>.
/// </summary>
public sealed class TickFrame
{
    /// <summary>The norm pass has run: actions recorded from now on are judged the moment they are recorded.</summary>
    public bool NormsEvaluated { get; set; }

    /// <summary>The perception-of-anomalies pass has run: later anomalies are perceived the moment they are judged.</summary>
    public bool AnomaliesPerceived { get; set; }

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

    /// <summary>The player asked to put on (or take off) the uniform at their hiding spot this tick.</summary>
    public bool ChangeRoleRequested { get; set; }

    /// <summary>Mini-game inputs received this tick.</summary>
    public List<MiniGames.MiniGameInput> MiniGameInputs { get; } = new();

    public void Clear()
    {
        NewActions.Clear();
        NormsEvaluated = false;
        AnomaliesPerceived = false;
        SightOfPlayer.Clear();
        Anomalies.Clear();
        Interactions.Clear();
        HideRequested = false;
        ChangeRoleRequested = false;
        MiniGameInputs.Clear();
    }
}
