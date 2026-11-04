using Wdid.Core.Geometry;

namespace Wdid.Core.Commands;

/// <summary>Walk/run direction; persists until the next MoveCommand. Zero stops. Cancels the autopilot.</summary>
public sealed record MoveCommand(Vec2 Direction) : ICommand;
