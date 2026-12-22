namespace Wdid.Core.Events;

/// <summary>
/// An open request ended: <paramref name="Served"/> by the player, or ran out and was ignored (that act is judged like
/// any other). Lets views take the request marker down and the summary count both.
/// </summary>
public sealed record DutyClosed(long Tick, string NpcId, bool Served) : IWorldEvent;
