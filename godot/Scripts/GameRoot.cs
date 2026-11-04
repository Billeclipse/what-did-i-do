using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Root of the playable scene. In M1 it only proves the Godot project can see Wdid.Core.
/// </summary>
public partial class GameRoot : Node2D
{
    /// <summary>True once the root finished building its children.</summary>
    public bool IsReady { get; private set; }

    public override void _Ready()
    {
        var clock = new Wdid.Core.Simulation.FixedStepClock(0.05, 8);
        GD.Print($"What Did I Do? scaffold ready (step {clock.StepSeconds}s).");
        IsReady = true;
    }
}
