using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Waking up, once the deepest layer is done (about eight seconds): the train pulls out with the player on board, the
/// dream comes apart upwards through its layers into morning light, and the words "YOU WOKE UP". The simulation rests
/// meanwhile; this only moves pictures. Any key skips it after two seconds. Its morning stays up behind the final screen.
/// </summary>
public partial class EndingView : CanvasLayer
{
    /// <summary>When the dream starts to come apart, when it is morning, and when it is over.</summary>
    public const float RiseAt = TrainPose.EndingSeconds, WakeAt = 5.8f, Length = 8f;

    /// <summary>Keys before this are still the ones that handed the briefcase over.</summary>
    public const float SkippableAt = 2f;

    private static readonly StringName RiseParameter = "rise";
    private ColorRect _sky = null!;
    private ShaderMaterial _material = null!;
    private Label _words = null!;
    private Label _place = null!;
    private TrainPose _train = null!;
    private IReadOnlyList<string> _layers = Array.Empty<string>();
    private Action<UiCue> _cue = _ => { };
    private Action _finished = () => { };
    private int _shownPlace = -1;

    /// <summary>Seconds since it started; negative when it has not.</summary>
    public float Seconds { get; private set; } = -1f;

    /// <summary>True from the first frame until it is over or skipped.</summary>
    public bool Playing { get; private set; }

    /// <summary>The big words, once they are up (read by the smoke test).</summary>
    public string Words => _words.Modulate.A > 0 ? _words.Text : "";

    public override void _Ready()
    {
        Layer = 3;
        Visible = false;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/waking.gdshader") };
        _sky = new ColorRect { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore };
        _sky.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_sky);
        _place = Line(20, Colors.White);
        _words = Line(64, new Color(0.24f, 0.2f, 0.3f));
        _words.Text = "YOU WOKE UP";
        _words.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
    }

    /// <summary>Starts it. <paramref name="layers"/>: the dream's layers from the top down; <paramref name="finished"/> runs once, at the end or when skipped.</summary>
    public void Start(TrainPose train, IReadOnlyList<string> layers, Action<UiCue> cue, Action finished)
    {
        (_train, _layers, _cue, _finished) = (train, layers, cue, finished);
        (Seconds, Playing) = (0f, true);
        cue(UiCue.LastTrainLeaves);
        Show(0f);
    }

    /// <summary>Moves it on (every frame in the game; tools step it themselves).</summary>
    public void Advance(float delta)
    {
        if (!Playing) return;
        var before = Seconds;
        Seconds = Math.Min(Length, Seconds + delta);
        if (before < WakeAt && Seconds >= WakeAt) _cue(UiCue.WokeUp);
        Show(Seconds);
        if (Seconds >= Length) Finish();
    }

    /// <summary>Any key, once it may be skipped.</summary>
    public override void _Input(InputEvent e)
    {
        if (!Playing || Seconds < SkippableAt || e is not InputEventKey { Pressed: true, Echo: false }) return;
        GetViewport().SetInputAsHandled();
        Finish();
    }

    private void Finish()
    {
        Playing = false;
        Seconds = Length;
        Show(Length);
        _words.Visible = _place.Visible = false; // only the morning stays
        _finished();
    }

    private void Show(float t)
    {
        _train.DriveOff(t);
        Visible = t >= RiseAt;
        var rise = Math.Clamp((t - RiseAt) / (WakeAt - RiseAt), 0f, 1f);
        _material.SetShaderParameter(RiseParameter, rise);
        _words.Modulate = new Color(1, 1, 1, Math.Clamp((t - WakeAt) / 0.5f, 0f, 1f));

        // The layers' names go by on the way up, the deepest first.
        var passed = rise * _layers.Count;
        var place = Math.Min((int)passed, _layers.Count - 1);
        if (place < 0) return;
        if (place != _shownPlace) _place.Text = _layers[_layers.Count - 1 - (_shownPlace = place)].ToUpperInvariant();
        var within = Math.Clamp(passed - place, 0f, 1f);
        _place.Modulate = new Color(1, 1, 1, MathF.Sin(within * MathF.PI));
        _place.OffsetTop = (within - 0.5f) * 220f;
        _place.OffsetBottom = _place.OffsetTop;
    }

    private Label Line(int size, Color color)
    {
        var label = UiSkin.Label(size, pixel: true);
        label.AddThemeColorOverride("font_color", color);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.Modulate = Colors.Transparent;
        AddChild(label);
        return label;
    }
}
