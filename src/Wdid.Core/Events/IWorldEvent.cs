namespace Wdid.Core.Events;

/// <summary>
/// Something that happened in the simulation, published through <see cref="IEventBus"/>.
/// The presentation layer reacts to events (toasts, sounds) instead of diffing state.
/// </summary>
public interface IWorldEvent
{
    /// <summary>Tick when it happened.</summary>
    long Tick { get; }
}
