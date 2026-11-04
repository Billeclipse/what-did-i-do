namespace Wdid.Core.Config;

/// <summary>Fixed-step timing of the simulation.</summary>
public sealed record SimulationConfig
{
    /// <summary>Seconds per <c>World.Tick()</c>.</summary>
    public required float TickSeconds { get; init; }

    /// <summary>Max ticks the presentation may run in one frame before dropping time.</summary>
    public required int MaxTicksPerFrame { get; init; }
}
