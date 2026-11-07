namespace Wdid.Core.Config;

/// <summary>
/// Everything static that defines a playable run: balance numbers, norms, the mission and the level.
/// Loaded once from JSON; never mutated by the simulation (dynamic data lives in <c>WorldState</c>).
/// </summary>
public sealed record GameConfig
{
    public required BalanceConfig Balance { get; init; }
    public required NormsConfig Norms { get; init; }
    public required MissionConfig Mission { get; init; }
    public required LevelConfig Level { get; init; }

    /// <summary>
    /// Short hash of the four data files the config was loaded from (line endings normalised), or empty for configs built
    /// in code. Recordings store it so a replay can refuse data that would not reproduce the run.
    /// </summary>
    public string DataVersion { get; init; } = "";
}
