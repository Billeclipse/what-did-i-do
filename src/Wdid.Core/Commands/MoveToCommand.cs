namespace Wdid.Core.Commands;

/// <summary>Autopilot: walk (or run) along an A* path to a tile. Used by scripts, tests and click-to-move.</summary>
public sealed record MoveToCommand(int X, int Y, bool Run) : ICommand;
