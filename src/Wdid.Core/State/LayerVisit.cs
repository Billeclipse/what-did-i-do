namespace Wdid.Core.State;

/// <summary>
/// One finished stay in a layer: which layer, the tick window of its part of the action log (what a per-layer summary
/// or verdict is built from) and how it ended.
/// </summary>
public sealed class LayerVisit
{
    /// <summary>1-based layer number.</summary>
    public int Layer { get; set; }
    public long FromTick { get; set; }

    /// <summary>Last tick of the stay (inclusive).</summary>
    public long ToTick { get; set; }

    /// <summary>True if the stay ended with the player thrown out by a collapse; false if the mission was finished.</summary>
    public bool KickedOut { get; set; }

    /// <summary>The verdict carry this stay was played under (tier id), or null.</summary>
    public string? Carry { get; set; }

    /// <summary>The verdict tier the stay ended with, or null for data without verdicts.</summary>
    public string? Verdict { get; set; }
    public double VerdictScore { get; set; }
}
