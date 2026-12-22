using Wdid.Judgment;

namespace Wdid.Core.Events;

/// <summary>The player (or world) did something that was recorded in the action log.</summary>
public sealed record ActionPerformed(long Tick, ActionRecord Action) : IWorldEvent;
