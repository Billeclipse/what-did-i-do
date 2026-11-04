using Godot;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// Root of the playable scene: owns the Core <see cref="World"/>, drives it with a fixed-step accumulator from
/// <c>_PhysicsProcess</c>, forwards keyboard input as commands and builds the views. No game rules here.
/// </summary>
public partial class GameRoot : Node2D
{
    private FixedStepClock? _clock;
    private readonly PlayerInput _input = new();

    /// <summary>When true (smoke test), the keyboard and real-time clock are ignored; call <see cref="Step"/> instead.</summary>
    public bool ScriptedMode { get; set; }

    /// <summary>Interpolation alpha used in scripted mode (1 = draw the latest tick; recorders set the tick fraction).</summary>
    public float ScriptedAlpha { get; set; } = 1f;

    /// <summary>Seed for the run (0 = derive from the clock).</summary>
    public ulong Seed { get; set; }

    public World World { get; private set; } = null!;
    public EventBus Bus { get; } = new();
    public ActorsView Actors { get; private set; } = null!;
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
        var camera = new CameraRig();
        AddChild(camera);
        camera.Bind(World, Actors);
        camera.MakeCurrent();

        var distortion = new DistortionLayer();
        AddChild(distortion);
        distortion.Bind(World);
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
        if (!ScriptedMode && World.State.Mission.Completed && Input.IsActionJustPressed(InputSetup.Restart))
            GetTree().ReloadCurrentScene();
    }

    /// <summary>Runs exactly one simulation tick (also used by the smoke test).</summary>
    public void Step()
    {
        if (World.State.Mission.Completed) return;
        Actors.CapturePrevious();
        World.Tick();
    }

    private void OnWorldEvent(IWorldEvent e)
    {
        Hud.OnEvent(e);
        if (e is MissionCompleted)
            SummaryView.Show(World.Config.Mission.Name, LevelSummaryBuilder.Build(World.Config, World.State.Log, World.State.Tick));
    }
}
