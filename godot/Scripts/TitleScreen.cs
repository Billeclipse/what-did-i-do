using Godot;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// The first screen: the painting over the whole window, the logo in its dark wall, the menu on its dark counter and the
/// best result so far in one small line. Explains nothing; the dream does that.
/// </summary>
public partial class TitleScreen : Control
{
    private static readonly StringName ViewParameter = "view";
    private ShaderMaterial _material = null!;
    private Label _best = null!;

    public MenuList Menu { get; private set; } = null!;
    public OptionsView Options { get; private set; } = null!;

    /// <summary>The best result as shown (empty without one).</summary>
    public string BestLine => _best.Text;

    public override void _Ready()
    {
        var app = App.Of(this);
        app.UseSavedSettings();
        (app.Sound.Bed, app.Sound.Tension, app.Sound.Hostile, app.Sound.Hushed) = (BedId.Title, 0f, false, false);
        app.Sound.Music.Current = SongId.Cafe;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/title.gdshader") };
        var painting = Picture("res://assets/key-art/title-background.jpg", TextureRect.StretchModeEnum.Scale);
        painting.Material = _material;
        painting.Resized += () => _material.SetShaderParameter(ViewParameter, painting.Size);
        painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var logo = Picture("res://assets/key-art/title-logo.png", TextureRect.StretchModeEnum.KeepAspectCentered);
        (logo.AnchorLeft, logo.AnchorRight, logo.AnchorTop, logo.AnchorBottom) = (0.18f, 0.82f, 0.02f, 0.185f);

        Menu = new MenuList();
        AddChild(Menu);
        Menu.AddChoice("Start dreaming", () => GetTree().ChangeSceneToFile(App.GameScene), 28);
        Menu.AddChoice("Options", OpenOptions, 28);
        Menu.AddChoice("Quit", () => App.Of(this).Quit(), 28);
        Menu.AnchorTop = Menu.AnchorBottom = 1;
        Menu.GrowVertical = GrowDirection.Begin;
        (Menu.OffsetLeft, Menu.OffsetTop, Menu.OffsetBottom) = (40, -58, -58);

        _best = UiSkin.Label(14);
        _best.AddThemeColorOverride("font_color", UiSkin.Muted);
        AddChild(_best);
        _best.AnchorTop = _best.AnchorBottom = 1;
        _best.GrowVertical = GrowDirection.Begin;
        (_best.OffsetLeft, _best.OffsetTop, _best.OffsetBottom) = (60, -26, -26);
        ShowBest(app.Rehearsal ? DreamRecords.Empty : RecordsFile.Load());

        var version = UiSkin.Label(12);
        version.Text = $"v{ProjectSettings.GetSetting("application/config/version").AsString()}";
        version.AddThemeColorOverride("font_color", UiSkin.Muted);
        AddChild(version);
        version.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        (version.GrowHorizontal, version.GrowVertical) = (GrowDirection.Begin, GrowDirection.Begin);
        (version.OffsetLeft, version.OffsetRight, version.OffsetTop, version.OffsetBottom) = (-12, -12, -8, -8);

        Options = new OptionsView { Closed = CloseOptions };
        AddChild(Options);
        Menu.Start();
    }

    public void ShowBest(DreamRecords records) =>
        _best.Text = records.Overall is not { } best ? "" : $"Best: {RunWords.Clock(best.Seconds)}" + (best.Verdict is { } verdict ? $" · {verdict}" : "");

    public void OpenOptions()
    {
        Menu.Visible = _best.Visible = false;
        Options.Open();
    }

    private void CloseOptions()
    {
        Menu.Visible = _best.Visible = true;
        MenuList.Mark(Menu.GetChild<Control>(1));
    }

    /// <summary>Key art is painted, not pixel art: filtered smoothly.</summary>
    private TextureRect Picture(string path, TextureRect.StretchModeEnum stretch)
    {
        var picture = new TextureRect
        {
            Texture = GD.Load<Texture2D>(path), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = stretch,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(picture);
        return picture;
    }
}
