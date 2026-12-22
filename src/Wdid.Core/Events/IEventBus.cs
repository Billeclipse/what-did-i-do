namespace Wdid.Core.Events;

/// <summary>Publish/subscribe channel for <see cref="IWorldEvent"/>s. Injected so tests can observe everything.</summary>
public interface IEventBus
{
    void Publish(IWorldEvent worldEvent);

    /// <summary>Registers a handler; dispose the result to unsubscribe.</summary>
    IDisposable Subscribe(Action<IWorldEvent> handler);
}
