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

    /// <summary>The dream's layers, or null for data without <c>layers.json</c> (a single, unmodified layer).</summary>
    public LayersConfig? Layers { get; init; }

    /// <summary>How a stay in a layer is judged, or null for data without <c>verdicts.json</c> (no verdicts, nothing carries).</summary>
    public VerdictsConfig? Verdicts { get; init; }

    /// <summary>The roles a player can wear, or null for data without <c>roles.json</c> (no uniforms anywhere).</summary>
    public RolesConfig? Roles { get; init; }

    /// <summary>What the dream says after a loss, or null for data without <c>hints.json</c> (it stays silent).</summary>
    public HintsConfig? Hints { get; init; }

    /// <summary>The words of the final screen, or null for data without <c>titles.json</c> (no title, no next goal).</summary>
    public TitlesConfig? Titles { get; init; }

    /// <summary>
    /// Set on the config a layer is played with (see <c>LayerComposer</c>): the loaded data it was derived from, so a
    /// composed config can be handed to anything that expects loaded data without its modifiers being applied twice.
    /// </summary>
    public GameConfig? ComposedFrom { get; init; }

    /// <summary>
    /// Short hash of the data files the config was loaded from (line endings normalised), or empty for configs built
    /// in code. Recordings store it so a replay can refuse data that would not reproduce the run.
    /// </summary>
    public string DataVersion { get; init; } = "";
}
