namespace Wdid.Core.Events;

/// <summary>The player tried to hide but could not (no spot in reach, or a hostile NPC is watching).</summary>
public sealed record HideRefused(long Tick, string Reason) : IWorldEvent;
