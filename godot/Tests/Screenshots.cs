using Godot;
using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.State;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool (needs a real display, e.g. xvfb-run): plays the smoke scenario at a watchable speed and saves PNGs at
/// key moments to the folder given by <c>-- --out &lt;dir&gt;</c> (optionally <c>--script &lt;file.json&gt;</c>, <c>--seed N</c>,
/// <c>--layer N</c> = start in that layer of the dream, <c>--speed X</c> = simulated seconds per real second, e.g. for <c>--write-movie</c> recordings). Not part of the automated checks.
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
    private ulong _seed = 7;
    private int _layer = 1;
    private double _speed;
    private double _tickDebt;
    private long _usedPulse = -1;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string? scriptPath = null;
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--out") _out = args[i + 1];
            if (args[i] == "--script") scriptPath = args[i + 1];
            if (args[i] == "--speed") _speed = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
            if (args[i] == "--seed") _seed = ulong.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
            if (args[i] == "--layer") _layer = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
        }
        DirAccess.MakeDirRecursiveAbsolute(_out);
        _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = _seed;
        _root.StartLayer = _layer;
        AddChild(_root);
        _root.Bus.Subscribe(_events.Add);
        var json = scriptPath is null ? Godot.FileAccess.GetFileAsString("res://Tests/smoke_script.json") : System.IO.File.ReadAllText(scriptPath);
        _runner = new ScriptRunner(_root.World, CommandScript.Parse(json));
    }

    public override void _Process(double delta)
    {
        var world = _root.World;
        // --speed N: N simulated seconds per real second (use with --write-movie --fixed-fps for videos); default 2 ticks/frame.
        _tickDebt += _speed > 0 ? delta * _speed / world.TickSeconds : 2;
        _root.ScriptedAlpha = _speed > 0 ? (float)Math.Clamp(_tickDebt - Math.Floor(_tickDebt), 0, 1) : 1f;
        while (_tickDebt >= 1 && !_runner.Done) // a script that descends is played through every layer
        {
            _tickDebt -= 1;
            _runner.BeforeTick();
            _root.Step();
        }

        if (world.TimeSeconds > 1.0) Shot("01_start");
        if (world.State.Npcs.Count(n => n.Mood != NpcMood.Friendly) >= 2) Shot("02_noticed");
        if (world.State.Npcs.Count(n => n.Mood == NpcMood.Hostile) >= 1 && !world.State.Player.Hidden) Shot("02b_hostile");
        if (_root.Overlay.Showing && world.TimeSeconds > 13) Shot("03_minigame");
        if (world.State.Mission.StepIndex == 3 && world.State.Player.Position.Y < 8) Shot("04_station");
        // S2 — noticing made readable. Pulses last 0.6 s, so use --speed 1..3 to catch them early.
        var notice = _root.Notice;
        var sincePulse = notice.PulseTick < 0 ? long.MaxValue : world.State.Tick - notice.PulseTick;
        if (notice.Watchers > 0 && world.TimeSeconds > 2 && world.State.Npcs.All(n => n.Mood == NpcMood.Friendly)) Shot("s2_watched");
        // One pulse per picture: a pulse already used for one shot is never used for another, so the images differ.
        if (sincePulse <= 5 && notice.PulseTick != _usedPulse)
        {
            // In a populated level a shocked witness nearly always has someone to alarm, so the two pictures are two
            // different shocks: the first one seen, then the next one that raised an alarm.
            var alarmed = notice.AlarmTick == notice.PulseTick;
            var name = notice.PulseShocked && (!alarmed || !_taken.Contains("s2_shock")) ? "s2_shock"
                : alarmed ? "s2_alarm"
                : notice.PulseWitnesses >= 4 ? "s2_noticed_4plus"
                : notice.PulseWitnesses >= 2 ? "s2_noticed_2_3"
                : "s2_noticed_1";
            // A plain "noticed" picture must not carry the fading lines of an earlier alarm.
            var alarmFading = notice.AlarmTick >= 0 && world.State.Tick - notice.AlarmTick <= 20;
            if ((notice.PulseShocked || !alarmFading) && Shot(name, 2)) _usedPulse = notice.PulseTick;
        }

        if (world.State.Npcs.Any(n => n.Mood == NpcMood.Suspicious)) Shot("s2_suspicious");
        if (world.State.Npcs.Any(n => n.Mood == NpcMood.Hostile) && !world.State.Player.Hidden) Shot("s2_hostile");
        if (world.State.Npcs.Any(n => n.Mood == NpcMood.Searching && AwarenessView.IsLookingFor(n, out var spot) && Wdid.Core.Geometry.Vec2.Distance(n.Position, spot) > 3f)) Shot("s2_searching");
        if (world.State.Mission.Completed && _runner.Done && ++_framesAfterEnd > 8)
        {
            Shot("05_summary");
            if (_taken.Contains("05_summary")) GetTree().Quit(0);
        }
    }

    /// <summary>Captures a few frames after the moment is first seen (the viewport image lags one frame behind).</summary>
    private bool Shot(string name, int afterFrames = 4)
    {
        if (_taken.Contains(name)) return false;
        _pending[name] = _pending.GetValueOrDefault(name) + 1;
        if (_pending[name] < afterFrames) return false;
        _taken.Add(name);
        var image = GetViewport().GetTexture().GetImage();
        var path = $"{_out}/{name}.png";
        image.SavePng(path);
        GD.Print($"saved {path}");
        return true;
    }
}
