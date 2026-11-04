using Godot;

namespace Wdid.Presentation;

/// <summary>A plain full-screen Control whose drawing is supplied by its owner (keeps overlays free of extra node types).</summary>
public partial class DrawCanvas : Control
{
    public Action<Control>? OnDraw { get; set; }

    public override void _Draw() => OnDraw?.Invoke(this);
}
