using Wdid.Core.Commands;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;

namespace Wdid.Core.Scripting;

/// <summary>
/// The scripted player's habit of serving every request of the worn role (<c>"autoDuties": "serve"</c>): walk over to whoever
/// asked, press E within reach, and when the request is closed walk back to where the script was going (or standing).
/// A script can't know when a request comes — that is up to the dream — so this plays the part a human would improvise,
/// with the same commands. While it is busy the script waits.
/// </summary>
public sealed class DutyServer
{
    private readonly World _world;
    private string? _serving;
    private GridPos _requesterTile;
    private MoveToCommand? _resume;
    private double _pausedAt;
    private long _lastIssued = -1;

    public DutyServer(World world) => _world = world;

    /// <summary>Serve requests (true) or leave them to run out (false, the default).</summary>
    public bool Serve { get; set; }

    /// <summary>The script's last auto-walk, resumed after serving; null after a manual move or stop.</summary>
    public MoveToCommand? LastWalk { get; set; }

    /// <summary>True when the last <see cref="Handle"/> enqueued a command.</summary>
    public bool IssuedCommand { get; private set; }

    /// <summary>
    /// Takes over while a request is being served. Returns true while busy (the script must not act or wait this tick) and
    /// reports in <paramref name="paused"/> how long the script has been held up since the last call.
    /// </summary>
    public bool Handle(List<string> messages, out double paused)
    {
        IssuedCommand = false;
        paused = 0;
        var now = _world.TimeSeconds;
        var player = _world.State.Player;
        if (_serving is null)
        {
            if (!Serve || player.DutyRequesterId is not { } asked || player.Hidden || player.IsChanging) return false;
            _serving = asked;
            _pausedAt = now;
            _resume = LastWalk ?? new MoveToCommand((int)MathF.Floor(player.Position.X), (int)MathF.Floor(player.Position.Y), false);
            messages.Add($"[{now:0.0}s] serving {_world.Context.Lookup.NameOf(asked)}");
            WalkToRequester();
            return true;
        }

        paused = now - _pausedAt;
        _pausedAt = now;
        if (_world.State.Tick <= _lastIssued) return true; // let the last command take effect first
        if (player.DutyRequesterId != _serving && !player.IsServing)
        {
            // Served (or it ran out on the way): back to what the script was doing.
            _serving = null;
            Issue(_resume!);
            LastWalk = _resume;
            return true;
        }

        if (player.IsServing || player.Hidden) return true;
        var requester = _world.State.Npcs.First(n => n.Id == _serving);
        if (Vec2.Distance(requester.Position, player.Position) <= _world.Config.Roles!.Duty!.ServeRange) Issue(new InteractCommand());
        else if (GridPos.FromWorld(requester.Position) != _requesterTile || (player.AutoPath is null && !player.IsMoving)) WalkToRequester();
        return true;
    }

    private void WalkToRequester()
    {
        var requester = _world.State.Npcs.First(n => n.Id == _serving);
        _requesterTile = GridPos.FromWorld(requester.Position);
        Issue(new MoveToCommand(_requesterTile.X, _requesterTile.Y, false));
    }

    private void Issue(ICommand command)
    {
        _world.Enqueue(command);
        _lastIssued = _world.State.Tick;
        IssuedCommand = true;
    }
}
