namespace Wdid.Core.MiniGames;

/// <summary>
/// A short calm-down mini-game. Pure, deterministic logic (seeded at start, advanced by fixed ticks and inputs);
/// the presentation only draws it. Games persist their own state as JSON so the world can be saved mid-game
/// and new games can be added without touching other code (register them in <see cref="MiniGameRegistry"/>).
/// </summary>
public interface IMiniGame
{
    /// <summary>Registry id, e.g. "breathe".</summary>
    string Id { get; }

    /// <summary>One-line instruction for the overlay.</summary>
    string Instructions { get; }

    MiniGameStatus Status { get; }

    /// <summary>Resets the game; all randomness derives from <paramref name="seed"/>.</summary>
    void Start(int seed);

    void Apply(MiniGameInput input);

    void Tick(float dt);

    /// <summary>Serializes the full game state.</summary>
    string SaveState();

    /// <summary>Restores a state produced by <see cref="SaveState"/>.</summary>
    void LoadState(string json);

    /// <summary>
    /// Auto-player for scripts, tests and the smoke test: the input a perfect (or a deliberately bad) player would
    /// give now, or null to wait.
    /// </summary>
    MiniGameInput? SuggestInput(bool aimToWin);
}
