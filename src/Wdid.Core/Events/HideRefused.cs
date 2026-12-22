namespace Wdid.Core.Events;

/// <summary>
/// The player tried to hide but could not (no spot in reach, or a hostile NPC is watching). When it was too far,
/// <paramref name="NearestSpotId"/> is the spot views point out.
/// </summary>
public sealed record HideRefused(long Tick, string Reason, string? NearestSpotId = null) : IWorldEvent;
