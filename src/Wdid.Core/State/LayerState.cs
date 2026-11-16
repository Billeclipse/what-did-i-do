using System.Text.Json.Serialization;

namespace Wdid.Core.State;

/// <summary>
/// Where the run stands in the dream's depth: the current layer, when the stay in it began, and every earlier stay.
/// A run that never left the first layer is "pristine" and is left out of the saved state, so runs recorded before
/// layers existed keep their state hash.
/// </summary>
public sealed class LayerState
{
    /// <summary>The current layer, 1-based (1 = the surface).</summary>
    public int Number { get; set; } = 1;

    /// <summary>First tick of the current stay in this layer.</summary>
    public long StartTick { get; set; }

    /// <summary><c>DreamState.Collapses</c> when the stay began; the difference is the collapses within this stay.</summary>
    public int CollapsesAtStart { get; set; }

    /// <summary>A collapse threw the player out of this layer: the next tick starts one layer up.</summary>
    public bool KickPending { get; set; }

    /// <summary>Earlier stays, oldest first (completed and descended from, or kicked out of).</summary>
    public List<LayerVisit> History { get; set; } = new();

    /// <summary>True while nothing layer-related has happened yet.</summary>
    [JsonIgnore]
    public bool IsPristine => Number == 1 && StartTick == 0 && CollapsesAtStart == 0 && !KickPending && History.Count == 0;
}
