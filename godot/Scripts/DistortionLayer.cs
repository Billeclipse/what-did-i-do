using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>Full-screen dream distortion (tint, wobble, vignette) driven by Dream Tension.</summary>
public partial class DistortionLayer : CanvasLayer
{
    private ShaderMaterial? _material;
    private World? _world;
    private float _shown;

    public void Bind(World world)
    {
        _world = world;
        Layer = 1;
        var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/distortion.gdshader") };
        rect.Material = _material;
        AddChild(rect);
    }

    public override void _Process(double delta)
    {
        if (_world is null || _material is null) return;
        var target = _world.State.Dream.Tension / 100f;
        _shown = Mathf.Lerp(_shown, target, (float)Math.Min(1, delta * 3));
        _material.SetShaderParameter("tension", _shown);
    }
}
