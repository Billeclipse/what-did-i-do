using Wdid.Core.Commands;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Scripting;

/// <summary>
/// Plays a <see cref="CommandScript"/> against a <see cref="World"/>: call <see cref="BeforeTick"/> before each
/// <c>World.Tick()</c>. Waits time out instead of hanging, and every timeout is reported in <see cref="Messages"/>.
/// A timeout on a step not marked <see cref="ScriptStep.Optional"/>, or hitting the script's time limit before the last
/// step, makes the run <see cref="Failed"/>: SimRunner, the tests and the Godot checks treat that as a failure, so a
/// scenario that stopped happening as written can never pass silently.
/// </summary>
public sealed class ScriptRunner
{
    private readonly World _world;
    private readonly CommandScript _script;
    private int _index;
    private double _stepStartedAt;
    private string _autoMode = "off";
    private long _lastCommandTick = -1;
    private readonly DutyServer _duties;
    private bool _stoppedByTimeLimit;
    private int _layer;
    private int _stays;

    public ScriptRunner(World world, CommandScript script)
    {
        _world = world;
        _script = script;
        _stepStartedAt = world.TimeSeconds;
        _layer = world.State.Layer.Number;
        _stays = world.State.Layer.History.Count;
        _duties = new DutyServer(world);
    }

    /// <summary>True when all steps ran, the script's time limit was hit or the dream threw the player out of the layer.</summary>
    public bool Finished => _index >= _script.Steps.Count || _stoppedByTimeLimit || KickedOut;

    /// <summary>
    /// True when there is nothing left to play: the script finished, or the mission is complete and the script does not
    /// go on to descend. Loops that play multi-layer scripts run until this; single-layer ones may stop at mission end.
    /// </summary>
    public bool Done => Finished || (_world.State.Mission.Completed && !HasDescentAhead);

    /// <summary>
    /// The dream collapsed too often and threw the player out of the layer: up one, or in the first layer back to its start. A script is written
    /// for the layers it descends through, so it stops here; whether that is a failure is the caller's call.
    /// </summary>
    public bool KickedOut { get; private set; }

    private bool HasDescentAhead
    {
        get
        {
            for (var i = _index; i < _script.Steps.Count; i++)
                if (_script.Steps[i].Do == "descend") return true;
            return false;
        }
    }

    /// <summary>Notes, timeouts and step progress, in order.</summary>
    public List<string> Messages { get; } = new();

    /// <summary>Number of required waits that timed out (the script time limit counts as one).</summary>
    public int Timeouts { get; private set; }

    /// <summary>Number of optional waits that timed out; these are logged but do not fail the run.</summary>
    public int OptionalTimeouts { get; private set; }

    /// <summary>True when a required wait timed out or the script ran out of time.</summary>
    public bool Failed => Timeouts > 0;

    /// <summary>All messages as one block, for assertion failures and console reports.</summary>
    public string Report => string.Join(Environment.NewLine, Messages);

    /// <summary>Enqueues due commands and advances past satisfied waits.</summary>
    public void BeforeTick()
    {
        var layer = _world.State.Layer.Number;
        var history = _world.State.Layer.History;
        if (history.Count > _stays && history[^1].KickedOut && !KickedOut)
        {
            KickedOut = true;
            Messages.Add(layer == _layer
                ? $"[{_world.TimeSeconds:0.0}s] layer {layer} starts over: the script stops here"
                : $"[{_world.TimeSeconds:0.0}s] thrown out of layer {_layer}, back up to layer {layer}: the script stops here");
        }

        _stays = history.Count;
        _layer = layer;
        if (!Finished && _duties.Handle(Messages, out var paused))
        {
            // Serving a request: the script waits (and its waits don't time out meanwhile).
            _stepStartedAt += paused;
            if (_duties.IssuedCommand) _lastCommandTick = _world.State.Tick;
            AutoPlayMiniGame();
            return;
        }

        var guard = 64;
        string? skippedBecause = null;
        var skipped = 0;
        while (!Finished && guard-- > 0)
        {
            var step = _script.Steps[_index];
            if (step.Unless is not null && IsSatisfied(step with { Wait = step.Unless }, 0))
            {
                // Already achieved: nothing to do or wait for. A run of such steps is reported as one line.
                if (step.Unless != skippedBecause)
                {
                    ReportSkipped(skippedBecause, skipped);
                    skippedBecause = step.Unless;
                    skipped = 0;
                }

                skipped++;
                Advance();
                continue;
            }

            ReportSkipped(skippedBecause, skipped);
            skippedBecause = null;
            skipped = 0;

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
                if (step.Optional)
                {
                    OptionalTimeouts++;
                    Messages.Add($"[{_world.TimeSeconds:0.0}s] skipped: {step.Describe()}");
                }
                else
                {
                    Timeouts++;
                    Messages.Add($"[{_world.TimeSeconds:0.0}s] TIMEOUT: {step.Describe()}");
                }

                Advance();
                continue;
            }

            break;
        }

        ReportSkipped(skippedBecause, skipped);
        if (!Finished && _world.TimeSeconds >= _script.MaxSeconds)
        {
            _stoppedByTimeLimit = true;
            Timeouts++;
            Messages.Add($"[{_world.TimeSeconds:0.0}s] TIMEOUT: script time limit ({_script.MaxSeconds:0}s) reached at step {_index + 1}: {_script.Steps[_index].Describe()}");
        }

        AutoPlayMiniGame();
    }

    /// <summary>One line for a run of steps skipped by their <c>unless</c>, so a run shows which retries it needed.</summary>
    private void ReportSkipped(string? because, int count)
    {
        if (because is null || count == 0) return;
        Messages.Add($"[{_world.TimeSeconds:0.0}s] already {because}: skipped {count} step{(count == 1 ? "" : "s")}");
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
            case "move": _duties.LastWalk = null; _world.Enqueue(new MoveCommand(new Vec2(s.Dx, s.Dy))); break;
            case "stop": _duties.LastWalk = null; _world.Enqueue(new MoveCommand(Vec2.Zero)); break;
            case "run": _world.Enqueue(new RunCommand(s.On)); break;
            case "moveTo": Walk(new MoveToCommand(s.X, s.Y, s.Run)); break;
            case "moveToNpc":
                var target = _world.State.Everyone.First(n => n.Id == s.Value).Position;
                Walk(new MoveToCommand((int)MathF.Floor(target.X), (int)MathF.Floor(target.Y), s.Run));
                break;
            case "interact": _world.Enqueue(new InteractCommand()); break;
            case "take": _world.Enqueue(new TakeItemCommand()); break;
            case "jump": _world.Enqueue(new JumpCommand()); break;
            case "bend": _world.Enqueue(new BendCommand()); break;
            case "hide": _world.Enqueue(new HideCommand()); break;
            case "enterHiding": if (!_world.State.Player.Hidden) _world.Enqueue(new HideCommand()); break;
            case "leaveHiding": if (_world.State.Player.Hidden) _world.Enqueue(new HideCommand()); break;
            case "descend": _world.Enqueue(new DescendCommand()); break;
            case "changeRole": _world.Enqueue(new ChangeRoleCommand()); break;
            case "autoMiniGames": _autoMode = s.Mode ?? "off"; break;
            case "autoDuties": _duties.Serve = (s.Mode ?? "off") == "serve"; break;
            case "note": Messages.Add($"[{_world.TimeSeconds:0.0}s] {s.Text}"); break;
            default: throw new InvalidDataException($"Unknown script action '{s.Do}'.");
        }
    }

    private void Walk(MoveToCommand command)
    {
        _duties.LastWalk = command;
        _world.Enqueue(command);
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
            "layer" => st.Layer.Number == s.Count,
            "anyHostile" => st.Npcs.Any(n => n.Mood == NpcMood.Hostile),
            "noHostile" => st.Npcs.All(n => n.Mood != NpcMood.Hostile),
            "allFriendly" => st.Npcs.All(n => n.Mood == NpcMood.Friendly),
            "miniGameActive" => st.MiniGames.ActiveGameId is not null,
            "noMiniGame" => st.MiniGames.ActiveGameId is null,
            "miniGamesWon" => st.MiniGames.Won >= s.Count,
            "tensionBelow" => st.Dream.Tension < s.Amount,
            "collapsed" => st.Dream.Collapses >= Math.Max(1, s.Count),
            "trainPresent" => st.Mission.TrainPresent,
            "role" => st.Player.RoleId == (s.Value is null or "none" ? null : s.Value),
            "nearNpc" => st.Npcs.Any(n => n.Id == s.Value && Vec2.Distance(n.Position, st.Player.Position) <= (s.Amount > 0 ? s.Amount : 1.3f)),
            "unseen" => st.Npcs.All(n => !n.SeesPlayer || _world.Context.Lookup.Npcs[n.Id].Contact),
            "unwatched" => WatchForecast.Unwatched(_world, s.Amount),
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
