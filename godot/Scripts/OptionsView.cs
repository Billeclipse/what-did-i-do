using Godot;

namespace Wdid.Presentation;

/// <summary>
/// The options, the same on the title and in the pause menu: four volumes, music and all sound on or off, fullscreen and the list of keys. A change
/// is heard and seen at once and saved when the screen closes (Back or Esc).
/// </summary>
public partial class OptionsView : CenterContainer
{
    private static readonly StringName Cancel = "ui_cancel";

    private static readonly (string Key, string What)[] Keys =
    {
        ("W A S D", "move"), ("Shift", "run"), ("Space", "jump"), ("E", "use, take, talk, change clothes"), ("Q", "bend"), ("H", "hide, leave the hiding place"),
        ("Space, 1–4, arrows", "calm-down games"), ("Tab", "hold: the whole map"), ("Enter", "go one layer deeper"), ("N", "the numbers behind a verdict"),
        ("R", "after a layer: start over"), ("F9", "save the recording"), ("Esc", "pause, back"),
    };

    private MenuList _list = null!;
    private Button _music = null!, _mute = null!, _fullscreen = null!;
    private App _app = null!;

    /// <summary>Told when the options have closed.</summary>
    public Action Closed { get; set; } = () => { };

    public override void _Ready()
    {
        _app = App.Of(this);
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var panel = new PanelContainer();
        var frame = (StyleBoxTexture)UiSkin.Panel.Duplicate();
        frame.ContentMarginLeft = frame.ContentMarginRight = 28;
        frame.ContentMarginTop = frame.ContentMarginBottom = 20;
        panel.AddThemeStyleboxOverride("panel", frame);
        AddChild(panel);
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 40);
        panel.AddChild(columns);

        _list = new MenuList { CustomMinimumSize = new Vector2(330, 0) };
        _list.AddThemeConstantOverride("separation", 6);
        columns.AddChild(_list);
        AddVolume("Volume", s => s.Master, (s, v) => s with { Master = v });
        AddVolume("Music", s => s.Music, (s, v) => s with { Music = v });
        AddVolume("Effects", s => s.Effects, (s, v) => s with { Effects = v });
        AddVolume("Ambience", s => s.Ambience, (s, v) => s with { Ambience = v });
        _music = _list.AddChoice("", () => Change(_app.Settings with { MusicMuted = !_app.Settings.MusicMuted }), 16);
        _mute = _list.AddChoice("", () => Change(_app.Settings with { Muted = !_app.Settings.Muted }), 16);
        _fullscreen = _list.AddChoice("", () => Change(_app.Settings with { Fullscreen = !_app.Settings.Fullscreen }), 16);
        _list.AddChoice("Back", Close, 16);

        var side = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        side.AddThemeConstantOverride("separation", 22);
        columns.AddChild(side);
        var keys = new GridContainer { Columns = 2 };
        keys.AddThemeConstantOverride("h_separation", 16);
        keys.AddThemeConstantOverride("v_separation", 3);
        side.AddChild(keys);
        foreach (var (key, what) in Keys)
        {
            var name = UiSkin.Label(14);
            name.Text = key;
            var use = UiSkin.Label(14);
            use.Text = what;
            use.AddThemeColorOverride("font_color", UiSkin.Muted);
            keys.AddChild(name);
            keys.AddChild(use);
        }

        var credit = UiSkin.Label(12);
        credit.Text = "Music made with ElevenMusic";
        credit.AddThemeColorOverride("font_color", UiSkin.Muted);
        side.AddChild(credit);
        Change(_app.Settings);
    }

    public void Open()
    {
        Change(_app.Settings);
        Visible = true;
        MenuList.Mark(_list.GetChild(0).GetChild<Control>(1));
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        _app.SaveSettings();
        Closed();
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible || !e.IsActionPressed(Cancel)) return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    /// <summary>The window was closed with the options open.</summary>
    public override void _ExitTree()
    {
        if (Visible) _app.SaveSettings();
    }

    private void Change(GameSettings settings)
    {
        if (settings != _app.Settings) _app.Change(settings);
        _music.Text = settings.MusicMuted ? "MUSIC: OFF" : "MUSIC: ON";
        _mute.Text = settings.Muted ? "ALL SOUND: OFF" : "ALL SOUND: ON";
        _fullscreen.Text = settings.Fullscreen ? "FULLSCREEN: ON" : "FULLSCREEN: OFF";
    }

    private void AddVolume(string name, Func<GameSettings, int> read, Func<GameSettings, int, GameSettings> write)
    {
        var row = new VBoxContainer();
        var label = UiSkin.Label(16, pixel: true);
        var slider = new HSlider { MinValue = 0, MaxValue = 100, Step = 5, CustomMinimumSize = new Vector2(0, 22), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        slider.AddThemeStyleboxOverride("slider", Track(UiSkin.Inlay, Colors.White));
        slider.AddThemeStyleboxOverride("grabber_area", Track(UiSkin.Fill, new Color(0.45f, 0.8f, 1f)));
        slider.AddThemeStyleboxOverride("grabber_area_highlight", Track(UiSkin.Fill, Palette.PlayerMarker));
        void Show() => label.Text = $"{name.ToUpperInvariant()}  {read(_app.Settings)}";
        void Mark(bool on)
        {
            label.AddThemeColorOverride("font_color", on ? Colors.White : UiSkin.Muted);
            slider.AddThemeStyleboxOverride("grabber_area", Track(UiSkin.Fill, on ? Palette.PlayerMarker : new Color(0.45f, 0.8f, 1f)));
        }

        slider.ValueChanged += v =>
        {
            Change(write(_app.Settings, (int)v));
            _app.Sound.Play(SoundId.MenuMove); // so that a volume can be judged
            Show();
        };
        slider.FocusEntered += () => Mark(true);
        slider.FocusExited += () => Mark(false);
        slider.VisibilityChanged += () => { slider.SetValueNoSignal(read(_app.Settings)); Show(); };
        MenuList.Track(slider);
        Mark(false);
        row.AddChild(label);
        row.AddChild(slider);
        _list.AddChild(row);
    }

    private static StyleBoxTexture Track(StyleBoxTexture from, Color tint)
    {
        var box = (StyleBoxTexture)from.Duplicate();
        if (tint != Colors.White) box.ModulateColor = tint;
        box.ContentMarginTop = box.ContentMarginBottom = 6; // a slider's bar is as thick as its style's margins
        return box;
    }
}
