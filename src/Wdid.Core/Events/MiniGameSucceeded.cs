namespace Wdid.Core.Events;

/// <summary>A calm-down mini-game was won (the dream calms down).</summary>
public sealed record MiniGameSucceeded(long Tick, string GameId) : IWorldEvent;
