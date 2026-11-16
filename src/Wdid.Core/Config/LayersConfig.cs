namespace Wdid.Core.Config;

/// <summary>
/// The dream's depth (<c>layers.json</c>): an ordered list of layers, shallowest first. Finishing the mission in one
/// layer lets the player descend into the next; finishing the last one wins the dream. Data sets without this file
/// (playtest snapshots from before layers existed) are a single, unmodified layer.
/// </summary>
public sealed record LayersConfig
{
    public required IReadOnlyList<LayerConfig> Layers { get; init; }
}
