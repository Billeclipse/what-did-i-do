namespace Wdid.Core.Events;

/// <summary>A calm-down mini-game started.</summary>
public sealed record MiniGameStarted(long Tick, string GameId) : IWorldEvent;
