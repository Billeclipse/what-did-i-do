using Wdid.Core.Commands;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Scripting;

/// <summary>
/// Plays a <see cref="CommandScript"/> against a <see cref="World"/>: call <see cref="BeforeTick"/> before each
/// <c>World.Tick()</c>. Waits time out instead of hanging, and every timeout is reported in <see cref="Messages"/>.
/// </summary>
public sealed class ScriptRunner
{
    private readonly World _world;
    private readonly CommandScript _script;
    private int _index;
    private double _stepStartedAt;
    private string _autoMode = "off";
    private long _lastCommandTick = -1;

    public ScriptRunner(World world, CommandScript script)
    {
        _world = world;
        _script = script;
        _stepStartedAt = world.TimeSeconds;
    }

    /// <summary>True when all steps ran or the script's time limit was hit.</summary>
    public bool Finished => _index >= _script.Steps.Count || _world.TimeSeconds >= _script.MaxSeconds;

    /// <summary>Notes, timeouts and step progress, in order.</summary>
    public List<string> Messages { get; } = new();

    /// <summary>Number of waits that timed out.</summary>
    public int Timeouts { get; private set; }

    /// <summary>Enqueues due commands and advances past satisfied waits.</summary>
    public void BeforeTick()
    {
        var guard = 64;
        while (!Finished && guard-- > 0)
        {
            var step = _script.Steps[_index];
            if (step.Do is not null)
            {
                Execute(step);
                Advance();
                continue;
            }

            // Commands take effect on the next tick, so a wait is only checked once they have been processed.
            if (_world.State.Tick <= _lastCommandTick) break;
            var elapsed = _world.TimeSeconds - _stepStartedAt;
            if (IsSatisfied(step, elapsed))
            {
                Advance();
                continue;
            }

            if (step.Wait != "seconds" && elapsed >= step.Timeout)
            {
                Timeouts++;
                Messages.Add($"[{_world.TimeSeconds:0.0}s] TIMEOUT: {step.Describe()}");
                Advance();
                continue;
            }

            break;
        }

        AutoPlayMiniGame();
    }

    private void Advance()
    {
        _index++;
        _stepStartedAt = _world.TimeSeconds;
    }

    private void Execute(ScriptStep s)
    {
        _lastCommandTick = _world.State.Tick;
        switch (s.Do)
        {
            case "move": _world.Enqueue(new MoveCommand(new Vec2(s.Dx, s.Dy))); break;
            case "stop": _world.Enqueue(new MoveCommand(Vec2.Zero)); break;
            case "run": _world.Enqueue(new RunCommand(s.On)); break;
            case "moveTo": _world.Enqueue(new MoveToCommand(s.X, s.Y, s.Run)); break;
            case "moveToNpc":
                var target = _world.State.Npcs.First(n => n.Id == s.Value).Position;
                _world.Enqueue(new MoveToCommand((int)MathF.Floor(target.X), (int)MathF.Floor(target.Y), s.Run));
                break;
            case "interact": _world.Enqueue(new InteractCommand()); break;
            case "take": _world.Enqueue(new TakeItemCommand()); break;
            case "jump": _world.Enqueue(new JumpCommand()); break;
            case "bend": _world.Enqueue(new BendCommand()); break;
            case "hide": _world.Enqueue(new HideCommand()); break;
            case "enterHiding": if (!_world.State.Player.Hidden) _world.Enqueue(new HideCommand()); break;
            case "leaveHiding": if (_world.State.Player.Hidden) _world.Enqueue(new HideCommand()); break;
            case "autoMiniGames": _autoMode = s.Mode ?? "off"; break;
            case "note": Messages.Add($"[{_world.TimeSeconds:0.0}s] {s.Text}"); break;
            default: throw new InvalidDataException($"Unknown script action '{s.Do}'.");
        }
    }

    private bool IsSatisfied(ScriptStep s, double elapsed)
    {
        var st = _world.State;
        return s.Wait switch
        {
            "seconds" => elapsed >= s.Seconds,
            "arrived" => st.Player.AutoPath is null && !st.Player.IsMoving && !st.Player.IsJumping,
            "hidden" => st.Player.Hidden,
            "notHidden" => !st.Player.Hidden,
            "step" => _world.Context.CurrentStep.Id == s.Value && !st.Mission.Completed,
            "missionComplete" => st.Mission.Completed,
            "anyHostile" => st.Npcs.Any(n => n.Mood == NpcMood.Hostile),
            "noHostile" => st.Npcs.All(n => n.Mood != NpcMood.Hostile),
            "allFriendly" => st.Npcs.All(n => n.Mood == NpcMood.Friendly),
            "miniGameActive" => st.MiniGames.ActiveGameId is not null,
            "noMiniGame" => st.MiniGames.ActiveGameId is null,
            "miniGamesWon" => st.MiniGames.Won >= s.Count,
            "tensionBelow" => st.Dream.Tension < s.Amount,
            "trainPresent" => st.Mission.TrainPresent,
            "nearNpc" => st.Npcs.Any(n => n.Id == s.Value && Vec2.Distance(n.Position, st.Player.Position) <= (s.Amount > 0 ? s.Amount : 1.3f)),
            "unseen" => st.Npcs.All(n => !n.SeesPlayer || _world.Context.Lookup.Npcs[n.Id].Contact),
            "npcAt" => st.Npcs.Any(n => n.Id == s.Value && GridPos.FromWorld(n.Position) == new GridPos(s.X, s.Y) &&
                                      (s.Amount <= 0 || (n.Waiting && n.WaitRemaining >= s.Amount))),
            _ => throw new InvalidDataException($"Unknown script wait '{s.Wait}'."),
        };
    }

    private void AutoPlayMiniGame()
    {
        if (_autoMode == "off") return;
        var input = _world.ActiveMiniGame?.SuggestInput(_autoMode == "win");
        if (input is not null) _world.Enqueue(new MiniGameInputCommand(input));
    }
}
