using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Full-screen dream distortion (tint, wobble, vignette) driven by Dream Tension, plus what the current layer of the
/// dream looks like by itself: a constant strangeness and a shifted palette, both from <c>layers.json</c>, and
/// the blackout after a collapse. One material,
/// created once; a uniform is only pushed when its smoothed value actually changes.
/// </summary>
public partial class DistortionLayer : CanvasLayer
{
    private static readonly StringName TensionParameter = "tension";
    private static readonly StringName DepthParameter = "depth";
    private static readonly StringName HueParameter = "hue_shift";
    private ShaderMaterial? _material;
    private ColorRect? _black;
    private float _dark;
    private string _hint = "";
    private string _loss = "";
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

    /// <summary>How black the screen is after a collapse, 0..1 (read by the smoke test).</summary>
    public float Dark => _dark;

    /// <summary>What turned the dream, on the black and fading with it (hidden when there is nothing to say).</summary>
    public Label LossLine { get; private set; } = null!;

    /// <summary>The hint below it (empty when the dream says nothing).</summary>
    public Label BlackoutLine { get; private set; } = null!;

    public void Bind(World world)
    {
        _world = world;
        Layer = 1;
        var rect = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/distortion.gdshader") };
        rect.Material = _material;
        AddChild(rect);
        _black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_black);
        var lines = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        lines.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        lines.AnchorLeft = 0.18f;
        lines.AnchorRight = 0.82f;
        lines.AddThemeConstantOverride("separation", 18);
        _black.AddChild(lines);
        LossLine = Centred(28);
        LossLine.Visible = false;
        BlackoutLine = Centred(22);
        BlackoutLine.AddThemeColorOverride("font_color", Palette.Refuge);
        lines.AddChild(LossLine);
        lines.AddChild(BlackoutLine);
    }

    private static Label Centred(int size)
    {
        var label = UiSkin.Label(size);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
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

        // Black at once when the dream collapses, then half a second back into the light.
        var hint = _world.State.Dream.Hint ?? "";
        if (_world.State.Dream.BlackoutRemaining > 0 && !ReferenceEquals(hint, _hint)) BlackoutLine.Text = _hint = hint;
        var loss = _world.State.Dream.LossReason ?? "";
        if (_world.State.Dream.BlackoutRemaining > 0 && !ReferenceEquals(loss, _loss))
        {
            LossLine.Text = _loss = loss;
            LossLine.Visible = loss.Length > 0;
        }

        var dark = _world.State.Dream.BlackoutRemaining > 0 ? 1f : MathF.Max(0, _dark - ((float)delta * 2));
        if (dark != _dark)
        {
            _dark = dark;
            _black!.Visible = dark > 0;
            _black.Modulate = new Color(1, 1, 1, dark);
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
