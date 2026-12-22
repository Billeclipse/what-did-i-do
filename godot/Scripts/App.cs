using Godot;

namespace Wdid.Presentation;

/// <summary>
/// What outlives a scene change (autoload): the player's settings and the sound they act on. Tests and tools set
/// <see cref="Rehearsal"/> before they start a scene, so nothing of the player's is read or written.
/// </summary>
public partial class App : Node
{
    public const string TitleScene = "res://Scenes/Title.tscn", GameScene = "res://Scenes/Main.tscn";
    public static readonly StringName EffectsBus = "Effects", AmbienceBus = "Ambience", MusicBus = "Music";
    private bool _loaded;

    /// <summary>True: play for real, but leave the player's files and window alone.</summary>
    public bool Rehearsal { get; set; }

    public GameSettings Settings { get; private set; } = new();

    public SoundBoard Sound { get; } = new();

    public static App Of(Node node) => node.GetNode<App>("/root/App");

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        GetTree().AutoAcceptQuit = false; // closing the window goes through Quit, too
        InputSetup.EnsureActions();
        foreach (var bus in new[] { EffectsBus, AmbienceBus, MusicBus })
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, bus);
        }

        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.5f }); // many loud things at once must not clip
        Apply();
        AddChild(Sound);
    }

    /// <summary>Reads the player's settings, once. Called by the scenes a player starts in, never by tests.</summary>
    public void UseSavedSettings()
    {
        if (_loaded || Rehearsal) return;
        _loaded = true;
        Settings = GameSettings.Load();
        Apply();
        ApplyWindow();
    }

    /// <summary>Takes a change over at once; <see cref="SaveSettings"/> writes it when the options close.</summary>
    public void Change(GameSettings settings)
    {
        var window = settings.Fullscreen != Settings.Fullscreen;
        Settings = settings;
        Apply();
        if (window) ApplyWindow();
    }

    public void SaveSettings()
    {
        if (!Rehearsal) Settings.Save();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Quit();
    }

    /// <summary>Ends the game a moment later: the sound first, because the engine needs a few frames to let go of it.</summary>
    public async void Quit(int code = 0)
    {
        Sound.Shut();
        for (var from = Time.GetTicksMsec(); Time.GetTicksMsec() < from + 200;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetTree().Quit(code);
    }

    private void Apply()
    {
        SetVolume("Master", Settings.Master);
        SetVolume(EffectsBus, Settings.Effects);
        SetVolume(AmbienceBus, Settings.Ambience);
        SetVolume(MusicBus, Settings.Music);
        AudioServer.SetBusMute(AudioServer.GetBusIndex(MusicBus), Settings.MusicMuted);
        Sound.Music.On = !Settings.MusicMuted && Settings.Music > 0;
        AudioServer.SetBusMute(0, Settings.Muted);
    }

    private void ApplyWindow()
    {
        if (!Rehearsal) GetWindow().Mode = Settings.Fullscreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
    }

    /// <summary>Squared, so that half way sounds about half as loud.</summary>
    private static void SetVolume(StringName bus, int percent) =>
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(bus), Mathf.LinearToDb(MathF.Max(0.0001f, percent * percent / 10000f)));
}
