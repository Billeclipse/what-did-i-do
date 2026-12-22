namespace Wdid.Core.Events;

/// <summary>After a loss the dream said something about its <paramref name="Cause"/> (<paramref name="Step"/> 1 = the nudge); <paramref name="Turned"/> is what turned it.</summary>
public sealed record DreamHint(long Tick, string Cause, int Step, string Text, string? Turned = null) : IWorldEvent;
