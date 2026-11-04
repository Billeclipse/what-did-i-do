namespace Wdid.Core.State;

/// <summary>
/// Calm-down mini-game bookkeeping. The active game's own state is stored as a JSON blob written by the game
/// itself, so new mini-games can be added without changing this class.
/// </summary>
public sealed class MiniGameSessionState
{
    public string? ActiveGameId { get; set; }
    public string? ActiveGameState { get; set; }
    public string? LastGameId { get; set; }
    public float Cooldown { get; set; }
    public int Won { get; set; }
    public int Failed { get; set; }

    /// <summary>Successes since the player last hid (reset on leaving the hiding spot).</summary>
    public int SessionSuccesses { get; set; }
}
