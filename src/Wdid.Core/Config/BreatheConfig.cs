namespace Wdid.Core.Config;

/// <summary>Breathe: hold to inhale (circle grows), release in the target window.</summary>
public sealed record BreatheConfig
{
    public required float GrowPerSecond { get; init; }
    public required float ShrinkPerSecond { get; init; }
    public required float TargetMin { get; init; }
    public required float TargetMax { get; init; }
    public required int BreathsToWin { get; init; }
    public required int MistakesToLose { get; init; }
    public required float TimeLimitSeconds { get; init; }
}
