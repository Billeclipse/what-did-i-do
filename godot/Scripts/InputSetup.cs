using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Registers the game's input actions at startup (WASD move, Shift run, Space jump, E interact, Q bend, H hide,
/// Space/1–4/arrows for mini-games, Enter go one layer deeper, R restart, N the numbers behind a verdict, F9 save the recording, Tab hold for the whole map), and lets W/A/S/D move
/// through menus next to Godot's own arrow keys. Done in code so project.godot stays small and readable.
/// </summary>
public static class InputSetup
{
    public const string Up = "move_up", Down = "move_down", Left = "move_left", Right = "move_right";
    public const string Run = "run", Jump = "jump", Interact = "interact", Bend = "bend", Hide = "hide";
    public const string MiniAction = "mini_action", Restart = "restart", SaveRecording = "save_recording", Descend = "descend", Overview = "overview", Numbers = "numbers";
    public static readonly string[] MiniSymbols = { "mini_symbol_0", "mini_symbol_1", "mini_symbol_2", "mini_symbol_3" };

    /// <summary>Called once, by <see cref="App"/>.</summary>
    public static void EnsureActions()
    {
        Add(Up, Key.W);
        Add(Down, Key.S);
        Add(Left, Key.A);
        Add(Right, Key.D);
        Add(Run, Key.Shift);
        Add(Jump, Key.Space);
        Add(Interact, Key.E);
        Add(Bend, Key.Q);
        Add(Hide, Key.H);
        Add(MiniAction, Key.Space);
        Add(Restart, Key.R);
        Add(SaveRecording, Key.F9);
        Add(Overview, Key.Tab);
        Add(Numbers, Key.N);
        Add(Descend, Key.Enter, Key.KpEnter);
        Add(MiniSymbols[0], Key.Key1, Key.Up);
        Add(MiniSymbols[1], Key.Key2, Key.Right);
        Add(MiniSymbols[2], Key.Key3, Key.Down);
        Add(MiniSymbols[3], Key.Key4, Key.Left);
        AlsoMenu("ui_up", Key.W);
        AlsoMenu("ui_down", Key.S);
        AlsoMenu("ui_left", Key.A);
        AlsoMenu("ui_right", Key.D);
    }

    private static void Add(string action, params Key[] keys)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action);
        foreach (var key in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }

    private static void AlsoMenu(string action, Key key) => InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
}
