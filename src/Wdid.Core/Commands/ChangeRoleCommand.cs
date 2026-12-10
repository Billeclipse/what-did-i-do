namespace Wdid.Core.Commands;

/// <summary>
/// Put on the uniform at the hiding spot the player is in, or take off the role they wear (at any uniform spot). A command
/// of its own rather than "interact while hidden", so recordings made before roles existed can never start a change.
/// </summary>
public sealed record ChangeRoleCommand : ICommand;
