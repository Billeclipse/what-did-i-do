using Wdid.Core.Geometry;

namespace Wdid.Core.Events;

/// <summary>Someone was on the rails when the train needed them (or in it when it left) and now stands on the platform; views show the step back.</summary>
public sealed record SetDown(long Tick, string ActorId, Vec2 From, Vec2 To) : IWorldEvent;
