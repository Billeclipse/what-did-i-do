namespace Wdid.Core.Events;

/// <summary>
/// Someone the worn role serves (<paramref name="NpcId"/>) asks for something: serve them with E within
/// <paramref name="Seconds"/>, or it counts as ignoring them.
/// </summary>
public sealed record DutyRequested(long Tick, string NpcId, float Seconds) : IWorldEvent;
