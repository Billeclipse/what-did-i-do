using Godot;
using Wdid.Core.Config;
using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Layers;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// Root of the playable scene: owns the Core <see cref="World"/>, drives it with a fixed-step accumulator from
/// <c>_PhysicsProcess</c>, forwards keyboard input as commands and builds the views. No game rules here.
/// Every run is recorded (seed, data version, every command with its tick) and saved to
/// <see cref="RecordingsFolder"/> when the mission ends, on restart or quit, and on F9, so SimRunner
/// can replay real play exactly (<c>--replay</c>). When a layer's mission is finished the summary stays up until the
/// player descends (Enter) — a command like any other, so one recording holds the whole way down.
/// </summary>
public partial class GameRoot : Node2D
{
    private FixedStepClock? _clock;
    private readonly PlayerInput _input = new();
    private readonly StringName _saveRecordingAction = InputSetup.SaveRecording;
    private readonly StringName _numbersAction = InputSetup.Numbers;
    private CommandRecorder? _recorder;
    private readonly Dictionary<int, NewBest> _newBests = new();
    private LevelObjectsView _objects = null!;
    private GameSounds _sounds = null!;
    private ulong _shownFrame;
    private ulong _resumedFrame, _resumedPhysicsFrame;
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

    /// <summary>Where the train is drawn; updated once per frame, shared by everything that moves with it.</summary>
    public TrainPose Train { get; } = new();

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
    public EndingView Ending { get; private set; } = null!;

    public PauseMenu Pause { get; private set; } = null!;

    /// <summary>The player's best results; read and saved in real play only (tests set their own).</summary>
    public DreamRecords Records { get; set; } = DreamRecords.Empty;

    private bool KeepsFiles => !ScriptedMode && !App.Of(this).Rehearsal;

    /// <summary>Moments of the presentation that no Core event marks (for sound).</summary>
    public event Action<UiCue>? Cue;
    public DistortionLayer Distortion { get; private set; } = null!;
    public DuskLayer Dusk { get; private set; } = null!;
    public SignsView Signs { get; private set; } = null!;

    /// <summary>True once the root finished building its children.</summary>
    public bool IsReady { get; private set; }

    public override void _Ready()
    {
        RenderingServer.SetDefaultClearColor(Palette.Background);
        var config = GameDataLoader.LoadDefault();
        var seed = Seed != 0 ? Seed : (ulong)Time.GetTicksUsec();
        World = World.CreateNew(config, seed, Bus, startLayer: StartLayer);
        // Recorded in scripted mode too (so the soak test covers its cost), but only real play is written to disk.
        _recorder = new CommandRecorder(seed, World.State.Layer.Number);
        World.Recorder = _recorder;
        _startedAt = Time.GetDatetimeStringFromSystem();
        if (!ScriptedMode) App.Of(this).UseSavedSettings(); // the editor can start this scene without the title
        if (KeepsFiles)
        {
            Records = RecordsFile.Load();
            _recordingPath = RecordingsFolder.FileFor(_startedAt, kept: false);
        }

        _clock = new FixedStepClock(config.Balance.Simulation.TickSeconds, config.Balance.Simulation.MaxTicksPerFrame);

        var art = new SpriteCatalog();
        var tiles = new TileLayer();
        AddChild(tiles);
        tiles.Bind(World.Map, art);
        _objects = new LevelObjectsView();
        AddChild(_objects);
        Train.Bind(World);
        _objects.Bind(World, art, Train);
        Roles = new RoleReadout(World);
        Dusk = new DuskLayer(); // between the map and the people: it dims only what was drawn before it
        AddChild(Dusk);
        Signs = new SignsView(); // above the dusk, below the people
        AddChild(Signs);
        Signs.Bind(World);
        Actors = new ActorsView();
        AddChild(Actors);
        Actors.Bind(World, Roles, art, Train);
        Dusk.Bind(World, Actors, _objects);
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
        Ending = new EndingView();
        AddChild(Ending);
        SummaryView = new SummaryView { Cue = c => Cue?.Invoke(c) };
        AddChild(SummaryView);
        Pause = new PauseMenu();
        Pause.Bind(this);
        AddChild(Pause);

        Bus.Subscribe(OnWorldEvent);
        _sounds = new GameSounds(this, App.Of(this).Sound);
        GD.Print($"What Did I Do? loaded '{config.Level.Name}' with {World.State.Npcs.Count} projections (seed {seed}, layer {World.State.Layer.Number} of {World.LayerCount}).");
        IsReady = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (ScriptedMode || _clock is null) return;
        if (!World.State.Mission.Completed && Engine.GetPhysicsFrames() > _resumedPhysicsFrame) _input.Poll(World);
        var steps = _clock.Advance(delta);
        for (var i = 0; i < steps; i++) Step();
    }

    public override void _Process(double delta)
    {
        Actors.Alpha = ScriptedMode || _clock is null ? ScriptedAlpha : (float)_clock.Alpha;
        Train.Update(World, Actors.Alpha);
        _sounds.Update();
        if (ScriptedMode || Engine.GetProcessFrames() <= _resumedFrame) return;
        if (Ending.Playing) Ending.Advance((float)delta);
        if (Input.IsActionJustPressed(_saveRecordingAction)) SaveRecording(announce: true, keep: true);
        if (!SummaryView.Showing || Engine.GetProcessFrames() <= _shownFrame) return; // the key that skipped the ending does nothing else
        if (Input.IsActionJustPressed(_numbersAction)) SummaryView.ToggleNumbers();
        if (World.CanDescend && Input.IsActionJustPressed(InputSetup.Descend)) Descend();
        else if (World.State.Mission.Completed && Input.IsActionJustPressed(InputSetup.Restart))
            GetTree().ReloadCurrentScene();
    }

    /// <summary>The key that closed the pause menu must not also jump, close a hint or go a layer deeper.</summary>
    public void OnResumed() => (_resumedFrame, _resumedPhysicsFrame) = (Engine.GetProcessFrames() + 1, Engine.GetPhysicsFrames() + 1);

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
    /// Writes the recording (overwriting this run's file; <paramref name="keep"/> takes it out of the automatic ones for good). Returns the absolute path, or null in tests and tools. Allocates,
    /// so it only runs on F9, at the end of the mission and when the scene exits — never per frame.
    /// </summary>
    public string? SaveRecording(bool announce, bool keep = false)
    {
        if (_recordingPath is null || _recorder is null) return null;
        var before = ProjectSettings.GlobalizePath(_recordingPath);
        if (keep) _recordingPath = RecordingsFolder.FileFor(_startedAt, kept: true);
        var path = ProjectSettings.GlobalizePath(_recordingPath);
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            if (path != before && System.IO.File.Exists(before)) System.IO.File.Move(before, path, overwrite: true);
            System.IO.File.WriteAllText(path, _recorder.ToRecording(World, _startedAt).ToJson());
        }
        catch (System.IO.IOException e)
        {
            GD.PushWarning($"Could not save the recording to {path}: {e.Message}");
            return null;
        }

        if (!OS.IsDebugBuild()) RecordingsFolder.KeepNewest(System.IO.Path.GetDirectoryName(path)!, RecordingsFolder.Newest);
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
        _sounds.AfterTick();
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
                Actors.ClearHops();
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
            case SetDown down:
                Actors.Hop(down.ActorId, down.From);
                break;
            case MissionCompleted:
                (var result, Records) = RunResult.Of(World, Records, _newBests);
                if (KeepsFiles && StartLayer == 1) RecordsFile.Save(Records); // a run started further down is no whole dream
                if (World.DreamWon) WakeUp(result);
                else ShowResult(result);
                CallDeferred(MethodName.SaveAtMissionEnd); // after this tick finished, so the summary hash matches the final state
                break;
        }
    }

    /// <summary>The way out: everything that belongs to playing goes, the ending plays, then the final screen.</summary>
    private void WakeUp(RunResult result)
    {
        Hud.Visible = Vignette.Visible = Overlay.Visible = Awareness.Visible = RoleView.Visible = false;
        var layers = World.LoadedConfig.Layers?.Layers.Select(l => l.Name).ToList() ?? new List<string> { World.Config.Level.Name };
        Ending.Start(Train, layers, c => Cue?.Invoke(c), () => ShowResult(result));
    }

    private void ShowResult(RunResult result)
    {
        _shownFrame = Engine.GetProcessFrames();
        SummaryView.Show(result);
    }
}
