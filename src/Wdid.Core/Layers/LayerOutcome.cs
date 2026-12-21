namespace Wdid.Core.Layers;

/// <summary>How a stay in a layer ended (or that it has not ended yet).</summary>
public enum LayerOutcome
{
    /// <summary>Still being played.</summary>
    InProgress,

    /// <summary>The mission was finished there.</summary>
    Completed,

    /// <summary>Too many collapses: the dream threw the player up one layer (or, in the first, back to its start).</summary>
    KickedOut,
}
