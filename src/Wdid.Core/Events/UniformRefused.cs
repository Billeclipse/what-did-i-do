namespace Wdid.Core.Events;

/// <summary>The player asked to change clothes where that is not possible (views point out where it is).</summary>
public sealed record UniformRefused(long Tick, string Reason) : IWorldEvent;
