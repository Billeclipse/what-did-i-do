using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Full-screen dream distortion (tint, wobble, vignette) driven by Dream Tension, plus what the current layer of the
/// dream looks like by itself: a constant strangeness and a shifted palette, both from <c>layers.json</c>. One material,
/// created once; a uniform is only pushed when its smoothed value actually changes.
/// </summary>
public partial class DistortionLayer : CanvasLayer
{
    private static readonly StringName TensionParameter = "tension";
    private static readonly StringName DepthParameter = "depth";
    private static readonly StringName HueParameter = "hue_shift";
    private ShaderMaterial? _material;
    private World? _world;
    private float _sent = -1f;
    private float _shown;
    private float _sentDepth = -1f;
    private float _depth;
    private float _sentHue = float.NaN;
    private float _hue;

    /// <summary>The layer strangeness and hue shift last sent to the shader (read by the smoke test).</summary>
    public float Depth => _depth;
    public float HueShift => _hue;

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
        var blend = (float)Math.Min(1, delta * 3);
        _shown = Mathf.Lerp(_shown, _world.State.Dream.Tension / 100f, blend);
        if (MathF.Abs(_shown - _sent) >= 0.002f)
        {
            _sent = _shown;
            _material.SetShaderParameter(TensionParameter, _shown);
        }

        // The layer's own look fades in over about a second after a descent (or back out after being thrown up).
        var layer = _world.Context.Layer;
        _depth = Mathf.Lerp(_depth, layer?.Distortion ?? 0f, blend);
        _hue = Mathf.Lerp(_hue, layer?.PaletteShift ?? 0f, blend);
        if (MathF.Abs(_depth - _sentDepth) >= 0.002f)
        {
            _sentDepth = _depth;
            _material.SetShaderParameter(DepthParameter, _depth);
        }

        if (!(MathF.Abs(_hue - _sentHue) < 0.001f))
        {
            _sentHue = _hue;
            _material.SetShaderParameter(HueParameter, _hue);
        }
    }
}
