namespace Wdid.Core.Commands;

/// <summary>
/// Go one layer deeper. Only does something once the mission is finished in a layer that has another one below it;
/// the descent is a command (not automatic) so the player first sees how the layer went, and so it is part of a recording.
/// </summary>
public sealed record DescendCommand : ICommand;
