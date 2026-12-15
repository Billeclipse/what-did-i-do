using Godot;

namespace Wdid.Presentation;

/// <summary>A plain Node2D whose drawing is supplied by its owner: a second draw layer without its own view type (the 2D twin of <see cref="DrawCanvas"/>).</summary>
public partial class DrawNode : Node2D
{
    public Action<Node2D>? OnDraw { get; set; }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw() => OnDraw?.Invoke(this);
}
