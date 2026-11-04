namespace Wdid.Core.State;

/// <summary>Global dream state: tension, attack pressure, and counters used by the level summary.</summary>
public sealed class DreamState
{
    /// <summary>0..100. Drives distortion in the presentation; collapse at the configured maximum.</summary>
    public float Tension { get; set; }
    public float AttackPressure { get; set; }

    /// <summary>True while at least one Projection is hostile.</summary>
    public bool IsHostile { get; set; }
    public int HostileEpisodes { get; set; }
    public int Collapses { get; set; }
}
