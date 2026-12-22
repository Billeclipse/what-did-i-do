using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Esc, or the window losing focus: everything stands still behind a menu. It pauses the scene tree and nothing else, so the
/// simulation gets no tick, no command and no time, and the recording knows nothing of it.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    private static readonly StringName Cancel = "ui_cancel";
    private GameRoot _root = null!;
    private Control _back = null!;
    private PanelContainer _panel = null!;

    public MenuList Menu { get; private set; } = null!;
    public OptionsView Options { get; private set; } = null!;
    public bool IsOpen => _back.Visible;

    public void Bind(GameRoot root) => _root = root;

    public override void _Ready()
    {
        Layer = 5;
        ProcessMode = ProcessModeEnum.Always;
        _back = new ColorRect { Color = new Color(0.02f, 0.02f, 0.06f, 0.6f), Visible = false };
        _back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_back);
        var centre = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        centre.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _back.AddChild(centre);
        (_panel, var stack) = UiSkin.Framed(10);
        centre.AddChild(_panel);
        var title = UiSkin.Label(26, pixel: true);
        title.Text = "PAUSED";
        title.HorizontalAlignment = HorizontalAlignment.Center;
        stack.AddChild(title);
        Menu = new MenuList { CustomMinimumSize = new Vector2(260, 0) };
        stack.AddChild(Menu);
        Menu.AddChoice("Continue", Close);
        Menu.AddChoice("Options", OpenOptions);
        Menu.AddChoice("Restart", () => GetTree().ReloadCurrentScene());
        Menu.AddChoice("Back to title", ToTitle);
        Options = new OptionsView { Closed = CloseOptions };
        _back.AddChild(Options);
    }

    public void Open()
    {
        if (IsOpen) return;
        GetTree().Paused = App.Of(this).Sound.Hushed = true;
        _back.Visible = true;
        Menu.Start();
    }

    public void Close()
    {
        if (!IsOpen) return;
        _back.Visible = false;
        GetTree().Paused = false;
        _root.OnResumed();
    }

    public void OpenOptions()
    {
        _panel.Visible = false;
        Options.Open();
    }

    private void CloseOptions()
    {
        _panel.Visible = true;
        MenuList.Mark(Menu.GetChild<Control>(1));
    }

    private void ToTitle() => GetTree().ChangeSceneToFile(App.TitleScene);

    public override void _Input(InputEvent e)
    {
        if (_root.ScriptedMode || !e.IsActionPressed(Cancel)) return;
        if (_root.Ending.Playing && !IsOpen) return; // any key skips the ending, this one too
        GetViewport().SetInputAsHandled(); // first: going to the title takes this node out of the tree
        if (IsOpen) Close();
        else if (_root.World.DreamWon) ToTitle();
        else Open();
    }

    public override void _Notification(int what)
    {
        // Nothing is left to miss on the final screen.
        if (what == NotificationApplicationFocusOut && _root is { ScriptedMode: false, IsReady: true } && !(_root.World.DreamWon && !_root.Ending.Playing)) Open();
    }

    /// <summary>The next scene must not start paused; until this one is gone, it stays so (no tick slips in on the way out).</summary>
    public override void _ExitTree()
    {
        if (IsOpen) GetTree().Paused = false;
    }
}
