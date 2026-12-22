using Godot;
using Wdid.Core.Commands;
using Wdid.Core.Geometry;
using Wdid.Core.MiniGames;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Reads the keyboard and turns it into Core commands. Only sends a command when something changed,
/// so the simulation sees the same command stream a script would produce.
/// </summary>
public sealed class PlayerInput
{
    private Vec2 _lastMove;
    private bool _lastRun;
    private bool _miniHeld;

    /// <summary>
    /// Forgets what was last sent, so held keys are sent again: after a layer change the player state is new and knows
    /// nothing of a direction or run key that is still down.
    /// </summary>
    public void Reset()
    {
        _lastMove = Vec2.Zero;
        _lastRun = false;
    }

    public void Poll(World world)
    {
        var hidden = world.State.Player.Hidden;
        var playing = world.State.MiniGames.ActiveGameId is not null;

        var x = Input.GetActionStrength(InputSetup.Right) - Input.GetActionStrength(InputSetup.Left);
        var y = Input.GetActionStrength(InputSetup.Down) - Input.GetActionStrength(InputSetup.Up);
        var move = new Vec2(x, y);
        if (move != _lastMove)
        {
            world.Enqueue(new MoveCommand(move));
            _lastMove = move;
        }

        var run = Input.IsActionPressed(InputSetup.Run);
        if (run != _lastRun)
        {
            world.Enqueue(new RunCommand(run));
            _lastRun = run;
        }

        // Also true when the key was let go while the game was paused, where nobody polled.
        var miniHeld = Input.IsActionPressed(InputSetup.MiniAction);
        var miniReleased = Input.IsActionJustReleased(InputSetup.MiniAction) || (_miniHeld && !miniHeld);
        _miniHeld = miniHeld;

        if (Input.IsActionJustPressed(InputSetup.Hide)) world.Enqueue(new HideCommand());

        // The hint after a loss also closes with Enter; anywhere else that key means something only once a layer is done.
        if (world.State.Dream.BlackoutRemaining > 0 && Input.IsActionJustPressed(InputSetup.Descend)) world.Enqueue(new InteractCommand());

        if (hidden)
        {
            // E while hidden changes clothes at a uniform spot (Core hints when there is no uniform here).
            if (Input.IsActionJustPressed(InputSetup.Interact)) world.Enqueue(new ChangeRoleCommand());
            if (!playing) return;
            if (Input.IsActionJustPressed(InputSetup.MiniAction)) world.Enqueue(new MiniGameInputCommand(MiniGameInput.Press));
            if (miniReleased) world.Enqueue(new MiniGameInputCommand(MiniGameInput.Release));
            for (var i = 0; i < InputSetup.MiniSymbols.Length; i++)
                if (Input.IsActionJustPressed(InputSetup.MiniSymbols[i])) world.Enqueue(new MiniGameInputCommand(MiniGameInput.Choose(i)));
            return;
        }

        if (Input.IsActionJustPressed(InputSetup.Jump)) world.Enqueue(new JumpCommand());
        if (Input.IsActionJustPressed(InputSetup.Interact)) world.Enqueue(new InteractCommand());
        if (Input.IsActionJustPressed(InputSetup.Bend)) world.Enqueue(new BendCommand());
    }
}
