using Wdid.Core.MiniGames;

namespace Wdid.Core.Commands;

/// <summary>Forwards an input to the active calm-down mini-game.</summary>
public sealed record MiniGameInputCommand(MiniGameInput Input) : ICommand;
