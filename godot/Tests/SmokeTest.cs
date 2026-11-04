using Godot;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Headless smoke test: loads the main scene and checks that it initialised.
/// Prints SMOKE TEST PASSED and exits 0, or prints the failure and exits 1.
/// </summary>
public partial class SmokeTest : Node
{
    private GameRoot? _root;
    private int _frames;

    public override void _Ready()
    {
        var scene = GD.Load<PackedScene>("res://Scenes/Main.tscn");
        _root = scene.Instantiate<GameRoot>();
        AddChild(_root);
    }

    public override void _Process(double delta)
    {
        _frames++;
        if (_frames < 3) return;
        if (_root is { IsReady: true, World: { } world })
        {
            world.Run(200);
        }

        if (_root is { IsReady: true, World.State.Tick: >= 200 })
        {
            GD.Print("SMOKE TEST PASSED");
            GetTree().Quit(0);
        }
        else
        {
            GD.PrintErr("SMOKE TEST FAILED: main scene did not initialise");
            GetTree().Quit(1);
        }
    }
}
