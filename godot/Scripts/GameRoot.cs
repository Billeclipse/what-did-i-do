using Godot;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// Root of the playable scene: owns the Core <see cref="World"/>, drives it with a fixed-step accumulator from
/// <c>_PhysicsProcess</c>, forwards keyboard input as commands and builds the views. No game rules here.
/// Every run is recorded (seed, data version, every command with its tick) and saved to
/// <c>user://recordings/run-&lt;timestamp&gt;.json</c> when the mission ends, on restart or quit, and on F9, so SimRunner
/// can replay real play exactly (<c>--replay</c>).
/// </summary>
public partial class GameRoot : Node2D
{
    private const string RecordingsDir = "user://recordings";

    private FixedStepClock? _clock;
    private readonly PlayerInput _input = new();
    private readonly StringName _saveRecordingAction = InputSetup.SaveRecording;
    private CommandRecorder? _recorder;
    private string _startedAt = "";
    private string? _recordingPath;

    /// <summary>When true (smoke test), the keyboard and real-time clock are ignored; call <see cref="Step"/> instead.</summary>
    public bool ScriptedMode { get; set; }

    /// <summary>Interpolation alpha used in scripted mode (1 = draw the latest tick; recorders set the tick fraction).</summary>
    public float ScriptedAlpha { get; set; } = 1f;

    /// <summary>Seed for the run (0 = derive from the clock).</summary>
    public ulong Seed { get; set; }

    public World World { get; private set; } = null!;
    public EventBus Bus { get; } = new();
    public ActorsView Actors { get; private set; } = null!;

    /// <summary>Who watches and what was just noticed; updated once per tick, read by the awareness views.</summary>
    public NoticeReadout Notice { get; private set; } = null!;
    public AwarenessView Awareness { get; private set; } = null!;
    public WatchedVignette Vignette { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public MiniGameOverlay Overlay { get; private set; } = null!;
    public SummaryView SummaryView { get; private set; } = null!;

    /// <summary>True once the root finished building its children.</summary>
    public bool IsReady { get; private set; }

    public override void _Ready()
    {
        InputSetup.EnsureActions();
        RenderingServer.SetDefaultClearColor(Palette.Background);
        var config = GameDataLoader.LoadDefault();
        var seed = Seed != 0 ? Seed : (ulong)Time.GetTicksUsec();
        World = World.CreateNew(config, seed, Bus);
        // Recorded in scripted mode too (so the soak test covers its cost), but only real play is written to disk.
        _recorder = new CommandRecorder(seed);
        World.Recorder = _recorder;
        _startedAt = Time.GetDatetimeStringFromSystem();
        if (!ScriptedMode)
            _recordingPath = $"{RecordingsDir}/run-{_startedAt.Replace(':', '-').Replace('T', '_')}.json";
        _clock = new FixedStepClock(config.Balance.Simulation.TickSeconds, config.Balance.Simulation.MaxTicksPerFrame);

        var tiles = new TileLayer();
        AddChild(tiles);
        tiles.Bind(World.Map);
        var objects = new LevelObjectsView();
        AddChild(objects);
        objects.Bind(World);
        Actors = new ActorsView();
        AddChild(Actors);
        Actors.Bind(World);
        Notice = new NoticeReadout(World);
        Awareness = new AwarenessView();
        AddChild(Awareness);
        Awareness.Bind(World, Actors, Notice);
        var camera = new CameraRig();
        AddChild(camera);
        camera.Bind(World, Actors);
        camera.MakeCurrent();

        var distortion = new DistortionLayer();
        AddChild(distortion);
        distortion.Bind(World);
        Vignette = new WatchedVignette();
        AddChild(Vignette);
        Vignette.Bind(World, Actors, Notice);
        Hud = new Hud();
        AddChild(Hud);
        Hud.Bind(World);
        Overlay = new MiniGameOverlay();
        AddChild(Overlay);
        Overlay.Bind(World);
        SummaryView = new SummaryView();
        AddChild(SummaryView);

        Bus.Subscribe(OnWorldEvent);
        GD.Print($"What Did I Do? loaded '{config.Level.Name}' with {World.State.Npcs.Count} projections (seed {seed}).");
        IsReady = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (ScriptedMode || _clock is null) return;
        if (!World.State.Mission.Completed) _input.Poll(World);
        var steps = _clock.Advance(delta);
        for (var i = 0; i < steps; i++) Step();
    }

    public override void _Process(double delta)
    {
        Actors.Alpha = ScriptedMode || _clock is null ? ScriptedAlpha : (float)_clock.Alpha;
        if (ScriptedMode) return;
        if (Input.IsActionJustPressed(_saveRecordingAction)) SaveRecording(announce: true);
        if (World.State.Mission.Completed && Input.IsActionJustPressed(InputSetup.Restart))
            GetTree().ReloadCurrentScene();
    }

    /// <summary>Saves the run so far when the scene goes away (restart or quit).</summary>
    public override void _ExitTree() => SaveRecording(announce: false);

    /// <summary>
    /// Writes the recording (overwriting this run's file). Returns the absolute path, or null in scripted mode. Allocates,
    /// so it only runs on F9, at the end of the mission and when the scene exits — never per frame.
    /// </summary>
    public string? SaveRecording(bool announce)
    {
        if (_recordingPath is null || _recorder is null) return null;
        var path = ProjectSettings.GlobalizePath(_recordingPath);
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, _recorder.ToRecording(World, _startedAt).ToJson());
        }
        catch (System.IO.IOException e)
        {
            GD.PushWarning($"Could not save the recording to {path}: {e.Message}");
            return null;
        }

        GD.Print($"Recording saved: {path} ({_recorder.Commands.Count} commands, tick {World.State.Tick})");
        if (announce) Hud.ShowToast($"Recording saved ({_recorder.Commands.Count} commands)");
        return path;
    }

    private void SaveAtMissionEnd() => SaveRecording(announce: true);

    /// <summary>Runs exactly one simulation tick (also used by the smoke test).</summary>
    public void Step()
    {
        if (World.State.Mission.Completed) return;
        Actors.CapturePrevious();
        World.Tick();
        Notice.Update();
    }

    private void OnWorldEvent(IWorldEvent e)
    {
        Hud.OnEvent(e);
        if (e is not MissionCompleted) return;
        SummaryView.Show(World.Config.Mission.Name, LevelSummaryBuilder.Build(World.Config, World.State.Log, World.State.Tick));
        CallDeferred(MethodName.SaveAtMissionEnd); // after this tick finished, so the summary hash matches the final state
    }
}
