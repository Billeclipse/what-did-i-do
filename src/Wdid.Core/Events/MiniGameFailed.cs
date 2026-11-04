namespace Wdid.Core.Events;

/// <summary>A calm-down mini-game was lost (no penalty: only time passed).</summary>
public sealed record MiniGameFailed(long Tick, string GameId) : IWorldEvent;
