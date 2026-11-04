using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Full-screen dream distortion (tint, wobble, vignette) driven by Dream Tension. One material, created once; the
/// uniform is only pushed when the smoothed value actually changes.
/// </summary>
public partial class DistortionLayer : CanvasLayer
{
    private static readonly StringName TensionParameter = "tension";
    private ShaderMaterial? _material;
    private float _sent = -1f;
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
        if (MathF.Abs(_shown - _sent) < 0.002f) return;
        _sent = _shown;
        _material.SetShaderParameter(TensionParameter, _shown);
    }
}
