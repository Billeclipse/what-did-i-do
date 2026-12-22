using Godot;

namespace Wdid.Presentation;

/// <summary>
/// What outlives a scene change (autoload): the player's settings and the audio buses they act on. Tests and tools set
/// <see cref="Rehearsal"/> before they start a scene, so nothing of the player's is read or written.
/// </summary>
public partial class App : Node
{
    public const string TitleScene = "res://Scenes/Title.tscn", GameScene = "res://Scenes/Main.tscn";
    public static readonly StringName EffectsBus = "Effects", AmbienceBus = "Ambience";
    private bool _loaded;

    /// <summary>True: play for real, but leave the player's files and window alone.</summary>
    public bool Rehearsal { get; set; }

    public GameSettings Settings { get; private set; } = new();

    public static App Of(Node node) => node.GetNode<App>("/root/App");

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        InputSetup.EnsureActions();
        foreach (var bus in new[] { EffectsBus, AmbienceBus })
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, bus);
        }

        Apply();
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

    private void Apply()
    {
        SetVolume("Master", Settings.Master);
        SetVolume(EffectsBus, Settings.Effects);
        SetVolume(AmbienceBus, Settings.Ambience);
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
