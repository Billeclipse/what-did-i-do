using Godot;

namespace Wdid.Presentation;

/// <summary>
/// The UI skin (design-art G4): the Pixel UI pack's "space" 9-slice darkened into the dusk's navy for every panel, its
/// inlay for bars and sign plates, and KenPixel for titles and numbers (it has no lowercase, so callers upper-case the
/// text once when it changes; running text keeps the default font). One place, so HUD, badge, summary, mini-games and
/// signs never drift apart. Loaded once; the resources are read-only after that.
/// </summary>
public static class UiSkin
{
    /// <summary>A frame for panels: rim light, body dark navy, slightly see-through.</summary>
    public static readonly StyleBoxTexture Panel = Box("res://assets/pixel-ui-pack/space.png", 3, new Color(0.34f, 0.36f, 0.5f, 0.94f), 10, 6);

    /// <summary>A recessed plate: bar backs and world signs.</summary>
    public static readonly StyleBoxTexture Inlay = Box("res://assets/pixel-ui-pack/space_inlay.png", 2, new Color(0.2f, 0.21f, 0.27f, 0.95f), 4, 1);

    /// <summary>A bar's fill (tinted by the bar's own modulate).</summary>
    public static readonly StyleBoxTexture Fill = Box("res://assets/pixel-ui-pack/space_inlay.png", 2, Colors.White, 0, 0);

    /// <summary>KenPixel: upper case and digits only.</summary>
    public static readonly Font Pixel = GD.Load<FontFile>("res://assets/kenney-fonts/kenpixel.ttf");

    /// <summary>Text colours used on the panels.</summary>
    public static readonly Color Text = new(0.93f, 0.94f, 1f), Muted = new(0.72f, 0.78f, 0.95f);

    private static StyleBoxTexture Box(string path, int margin, Color tint, int padX, int padY) => new()
    {
        Texture = GD.Load<Texture2D>(path) ?? throw new InvalidOperationException($"{path} does not load"),
        TextureMarginLeft = margin, TextureMarginTop = margin, TextureMarginRight = margin, TextureMarginBottom = margin,
        ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY,
        ModulateColor = tint,
    };

    /// <summary>A label in the skin's colours with a one-pixel shadow; <paramref name="pixel"/> = KenPixel.</summary>
    public static Label Label(int size, bool pixel = false)
    {
        var label = new Label();
        if (pixel) label.AddThemeFontOverride("font", Pixel);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", Text);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        return label;
    }

    /// <summary>A framed panel that sizes itself to a vertical stack of children.</summary>
    public static (PanelContainer Panel, VBoxContainer Stack) Framed(int separation = 2)
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Panel);
        var stack = new VBoxContainer();
        stack.AddThemeConstantOverride("separation", separation);
        panel.AddChild(stack);
        return (panel, stack);
    }
}
