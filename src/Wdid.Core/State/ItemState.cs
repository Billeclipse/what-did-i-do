using System.Text.Json.Serialization;
using Wdid.Core.Geometry;

namespace Wdid.Core.State;

/// <summary>Where an item is: on the ground at a position, or carried by someone.</summary>
public sealed class ItemState
{
    public required string Id { get; set; }
    public Vec2 Position { get; set; }
    public string? CarriedBy { get; set; }
    public bool Delivered { get; set; }

    [JsonIgnore]
    public bool OnGround => CarriedBy is null && !Delivered;

    /// <summary>A detached copy (for the step-start snapshot a collapse rewinds to).</summary>
    public ItemState Copy() => new() { Id = Id, Position = Position, CarriedBy = CarriedBy, Delivered = Delivered };
}
