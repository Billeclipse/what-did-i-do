using Godot;
using Wdid.Core.Config;
using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Layers;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Root of the playable scene: owns the Core <see cref="World"/>, drives it with a fixed-step accumulator from
/// <c>_PhysicsProcess</c>, forwards keyboard input as commands and builds the views. No game rules here.
/// Every run is recorded (seed, data version, every command with its tick) and saved to
/// <c>user://recordings/run-&lt;timestamp&gt;.json</c> when the mission ends, on restart or quit, and on F9, so SimRunner
/// can replay real play exactly (<c>--replay</c>). When a layer's mission is finished the summary stays up until the
/// player descends (Enter) — a command like any other, so one recording holds the whole way down.
/// </summary>
public partial class GameRoot : Node2D
{
    private const string RecordingsDir = "user://recordings";

    private FixedStepClock? _clock;
    private readonly PlayerInput _input = new();
    private readonly StringName _saveRecordingAction = InputSetup.SaveRecording;
    private CommandRecorder? _recorder;
    private LevelObjectsView _objects = null!;
    private string _startedAt = "";
    private string? _recordingPath;

    /// <summary>When true (smoke test), the keyboard and real-time clock are ignored; call <see cref="Step"/> instead.</summary>
    public bool ScriptedMode { get; set; }

    /// <summary>Interpolation alpha used in scripted mode (1 = draw the latest tick; recorders set the tick fraction).</summary>
    public float ScriptedAlpha { get; set; } = 1f;

    /// <summary>Seed for the run (0 = derive from the clock).</summary>
    public ulong Seed { get; set; }

    /// <summary>Layer the run starts in (1-based). The game starts on the surface; tools may look deeper.</summary>
    public int StartLayer { get; set; } = 1;

    public World World { get; private set; } = null!;
    public EventBus Bus { get; } = new();
    public ActorsView Actors { get; private set; } = null!;

    /// <summary>Who watches and what was just noticed; updated once per tick, read by the awareness views.</summary>
    public NoticeReadout Notice { get; private set; } = null!;
    public AwarenessView Awareness { get; private set; } = null!;

    /// <summary>The worn role, a change in progress, the open duty and who is staff; updated once per tick, read by the role views.</summary>
    public RoleReadout Roles { get; private set; } = null!;
    public RoleView RoleView { get; private set; } = null!;
    public WatchedVignette Vignette { get; private set; } = null!;
    public Hud Hud { get; private set; } = null!;
    public MiniGameOverlay Overlay { get; private set; } = null!;
    public SummaryView SummaryView { get; private set; } = null!;
    public DistortionLayer Distortion { get; private set; } = null!;
    public DuskLayer Dusk { get; private set; } = null!;
    public SignsView Signs { get; private set; } = null!;

    /// <summary>True once the root finished building its children.</summary>
    public bool IsReady { get; private set; }

    public override void _Ready()
    {
        InputSetup.EnsureActions();
        RenderingServer.SetDefaultClearColor(Palette.Background);
        var config = GameDataLoader.LoadDefault();
        var seed = Seed != 0 ? Seed : (ulong)Time.GetTicksUsec();
        World = World.CreateNew(config, seed, Bus, startLayer: StartLayer);
        // Recorded in scripted mode too (so the soak test covers its cost), but only real play is written to disk.
        _recorder = new CommandRecorder(seed, World.State.Layer.Number);
        World.Recorder = _recorder;
        _startedAt = Time.GetDatetimeStringFromSystem();
        if (!ScriptedMode)
            _recordingPath = $"{RecordingsDir}/run-{_startedAt.Replace(':', '-').Replace('T', '_')}.json";
        _clock = new FixedStepClock(config.Balance.Simulation.TickSeconds, config.Balance.Simulation.MaxTicksPerFrame);

        var art = new SpriteCatalog();
        var tiles = new TileLayer();
        AddChild(tiles);
        tiles.Bind(World.Map, art);
        _objects = new LevelObjectsView();
        AddChild(_objects);
        _objects.Bind(World, art);
        Roles = new RoleReadout(World);
        Dusk = new DuskLayer(); // between the map and the people: it dims only what was drawn before it
        AddChild(Dusk);
        Signs = new SignsView(); // above the dusk, below the people
        AddChild(Signs);
        Signs.Bind(World);
        Actors = new ActorsView();
        AddChild(Actors);
        Actors.Bind(World, Roles, art);
        Dusk.Bind(World, Actors);
        Notice = new NoticeReadout(World);
        Awareness = new AwarenessView();
        AddChild(Awareness);
        Awareness.Bind(World, Actors, Notice);
        RoleView = new RoleView();
        AddChild(RoleView);
        RoleView.Bind(World, Actors, Roles);
        var camera = new CameraRig();
        AddChild(camera);
        camera.Bind(World, Actors);
        camera.MakeCurrent();

        Distortion = new DistortionLayer();
        AddChild(Distortion);
        Distortion.Bind(World);
        Vignette = new WatchedVignette();
        AddChild(Vignette);
        Vignette.Bind(World, Actors, Notice);
        Hud = new Hud();
        AddChild(Hud);
        Hud.Bind(World, Roles, Actors, Awareness);
        Overlay = new MiniGameOverlay();
        AddChild(Overlay);
        Overlay.Bind(World);
        SummaryView = new SummaryView();
        AddChild(SummaryView);

        Bus.Subscribe(OnWorldEvent);
        GD.Print($"What Did I Do? loaded '{config.Level.Name}' with {World.State.Npcs.Count} projections (seed {seed}, layer {World.State.Layer.Number} of {World.LayerCount}).");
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
        if (World.CanDescend && Input.IsActionJustPressed(InputSetup.Descend)) Descend();
        else if (World.State.Mission.Completed && Input.IsActionJustPressed(InputSetup.Restart))
            GetTree().ReloadCurrentScene();
    }

    /// <summary>
    /// Goes one layer deeper once the mission is finished (also used by the smoke test): sends the command and runs the
    /// one tick that carries it out.
    /// </summary>
    public void Descend()
    {
        if (!World.CanDescend) return;
        World.Enqueue(new DescendCommand());
        Step();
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

    /// <summary>
    /// Runs exactly one simulation tick (also used by the smoke test). After a finished mission the simulation rests —
    /// unless a command is waiting, which is how a descent (from the key or from a script) gets carried out.
    /// </summary>
    public void Step()
    {
        if (World.State.Mission.Completed && World.PendingCommands == 0) return;
        Actors.CapturePrevious();
        World.Tick();
        Notice.Update();
        Roles.Update();
    }

    private void OnWorldEvent(IWorldEvent e)
    {
        Hud.OnEvent(e);
        switch (e)
        {
            case LayerChanged:
                // Another town: nothing of the old one may linger on screen or in the keys that are held.
                SummaryView.Dismiss();
                Actors.CapturePrevious();
                _input.Reset();
                break;
            case BendResisted resisted:
                _objects.Shudder(resisted.PropId);
                break;
            case HideRefused { NearestSpotId: { } spot }:
                Awareness.PointOutSpot(spot);
                break;
            case UniformRefused:
                RoleView.PointOutUniforms();
                break;
            case MissionCompleted:
                // The verdict shown is the one the descent will carry: both are judged from this stay's part of the log.
                var layer = World.State.Layer.Number;
                var next = World.CanDescend ? LayerComposer.Layer(World.LoadedConfig, layer + 1)?.Name : null;
                var stays = World.DreamWon ? LayerReport.Stays(World) : null;
                var stay = stays?[^1] ?? LayerReport.Current(World);
                SummaryView.Show(World.Config.Mission.Name, stay, World.LayerCount, next,
                    next is null ? null : LayerComposer.CarryOf(World.LoadedConfig, layer + 1, stay.Verdict?.Tier.Id),
                    stays, stays is null ? null : LayerReport.Overall(World, stays), World.Config.Roles);
                CallDeferred(MethodName.SaveAtMissionEnd); // after this tick finished, so the summary hash matches the final state
                break;
        }
    }
}
