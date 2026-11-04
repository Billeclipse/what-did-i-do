namespace Wdid.Core.Config;

/// <summary>Per-mini-game tuning, keyed by mini-game id.</summary>
public sealed record MiniGamesConfig
{
    public required BreatheConfig Breathe { get; init; }
    public required TotemConfig Totem { get; init; }
    public required KickConfig Kick { get; init; }
}
