using Godot;
using Wdid.Core.Config;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Root of the playable scene: owns the Core <see cref="World"/> and drives it with a fixed-step accumulator.
/// (M2: simulation only; the views arrive in M6.)
/// </summary>
public partial class GameRoot : Node2D
{
    private FixedStepClock? _clock;

    /// <summary>The running simulation.</summary>
    public World? World { get; private set; }

    /// <summary>True once the root finished building its children.</summary>
    public bool IsReady { get; private set; }

    public override void _Ready()
    {
        var config = GameDataLoader.LoadDefault();
        World = World.CreateNew(config, (ulong)Time.GetTicksUsec());
        _clock = new FixedStepClock(config.Balance.Simulation.TickSeconds, config.Balance.Simulation.MaxTicksPerFrame);
        GD.Print($"What Did I Do? loaded '{config.Level.Name}' with {World.State.Npcs.Count} projections.");
        IsReady = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (World is null || _clock is null) return;
        var steps = _clock.Advance(delta);
        for (var i = 0; i < steps; i++) World.Tick();
    }
}
