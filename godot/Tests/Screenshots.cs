using Godot;
using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.State;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool (needs a real display, e.g. xvfb-run): plays the smoke scenario at a watchable speed and saves PNGs at
/// key moments to the folder given by <c>-- --out &lt;dir&gt;</c>. Not part of the automated checks.
/// </summary>
public partial class Screenshots : Node
{
    private readonly List<IWorldEvent> _events = new();
    private readonly HashSet<string> _taken = new();
    private readonly Dictionary<string, int> _pending = new();
    private GameRoot _root = null!;
    private ScriptRunner _runner = null!;
    private string _out = "user://screenshots";
    private int _framesAfterEnd;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == "--out") _out = args[i + 1];
        DirAccess.MakeDirRecursiveAbsolute(_out);
        _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = 7;
        AddChild(_root);
        _root.Bus.Subscribe(_events.Add);
        _runner = new ScriptRunner(_root.World, CommandScript.Parse(Godot.FileAccess.GetFileAsString("res://Tests/smoke_script.json")));
    }

    public override void _Process(double delta)
    {
        var world = _root.World;
        for (var i = 0; i < 2 && !_runner.Finished && !world.State.Mission.Completed; i++)
        {
            _runner.BeforeTick();
            _root.Step();
        }

        if (world.TimeSeconds > 1.0) Shot("01_start");
        if (world.State.Npcs.Count(n => n.Mood != NpcMood.Friendly) >= 2) Shot("02_noticed");
        if (_root.Overlay.Showing && world.TimeSeconds > 13) Shot("03_minigame");
        if (world.State.Mission.StepIndex == 3 && world.State.Player.Position.Y < 8) Shot("04_station");
        if (world.State.Mission.Completed && ++_framesAfterEnd > 8)
        {
            Shot("05_summary");
            if (_taken.Contains("05_summary")) GetTree().Quit(0);
        }
    }

    /// <summary>Captures a few frames after the moment is first seen (the viewport image lags one frame behind).</summary>
    private void Shot(string name)
    {
        if (_taken.Contains(name)) return;
        _pending[name] = _pending.GetValueOrDefault(name) + 1;
        if (_pending[name] < 4) return;
        _taken.Add(name);
        var image = GetViewport().GetTexture().GetImage();
        var path = $"{_out}/{name}.png";
        image.SavePng(path);
        GD.Print($"saved {path}");
    }
}
