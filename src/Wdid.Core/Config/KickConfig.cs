namespace Wdid.Core.Config;

/// <summary>Kick: a marker sweeps a bar; press while inside a shrinking target zone, N times in a row.</summary>
public sealed record KickConfig
{
    public required float SweepPerSecond { get; init; }
    public required float StartZoneWidth { get; init; }
    public required float ShrinkPerHit { get; init; }
    public required int HitsToWin { get; init; }
    public required int MissesToLose { get; init; }
    public required float TimeLimitSeconds { get; init; }
}
