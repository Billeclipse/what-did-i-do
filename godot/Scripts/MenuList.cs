using Godot;

namespace Wdid.Presentation;

/// <summary>
/// A column of choices in the skin's lettering, used by the title, the pause menu and the options. Arrow keys or W/S move,
/// Enter or Space choose, the mouse does both; the marked line is always the one a key press would choose.
/// </summary>
public partial class MenuList : VBoxContainer
{
    private static readonly StyleBoxFlat Marked = new()
    {
        BgColor = new Color(0.08f, 0.08f, 0.16f, 0.75f), BorderColor = Palette.PlayerMarker, BorderWidthLeft = 4,
        ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 5, ContentMarginBottom = 5,
    };

    private static readonly StyleBoxEmpty Plain = new() { ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 5, ContentMarginBottom = 5 };

    public Button AddChoice(string text, Action chosen, int size = 22)
    {
        var button = new Button { Text = text.ToUpperInvariant(), Alignment = HorizontalAlignment.Left };
        button.AddThemeFontOverride("font", UiSkin.Pixel);
        button.AddThemeFontSizeOverride("font_size", size);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" }) button.AddThemeStyleboxOverride(state, Plain);
        button.AddThemeStyleboxOverride("focus", Marked);
        button.AddThemeColorOverride("font_color", UiSkin.Muted);
        foreach (var state in new[] { "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) button.AddThemeColorOverride(state, Colors.White);
        button.Pressed += () =>
        {
            App.Of(this).Sound.Play(SoundId.MenuSelect); // before the choice: it may leave this scene
            chosen();
        };
        Track(button);
        AddChild(button);
        return button;
    }

    /// <summary>The mouse marks what it points at, like the keys do.</summary>
    public static void Track(Control control)
    {
        control.MouseEntered += () => control.GrabFocus();
        control.FocusEntered += () => App.Of(control).Sound.Play(SoundId.MenuMove);
    }

    /// <summary>Marks the first choice.</summary>
    public void Start() => Mark(GetChild<Control>(0));

    /// <summary>Marks a line without a sound: the menu does it, not the player.</summary>
    public static void Mark(Control control)
    {
        var sound = App.Of(control).Sound;
        var silent = sound.Silent;
        sound.Silent = true;
        control.GrabFocus();
        sound.Silent = silent;
    }
}
