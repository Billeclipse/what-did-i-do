namespace Wdid.Core.Events;

/// <summary>Simple synchronous in-process event bus (handlers run in subscription order, deterministically).</summary>
public sealed class EventBus : IEventBus
{
    private readonly List<Action<IWorldEvent>> _handlers = new();

    /// <inheritdoc />
    public void Publish(IWorldEvent worldEvent)
    {
        foreach (var handler in _handlers.ToArray()) handler(worldEvent);
    }

    /// <inheritdoc />
    public IDisposable Subscribe(Action<IWorldEvent> handler)
    {
        _handlers.Add(handler);
        return new Subscription(() => _handlers.Remove(handler));
    }

    private sealed class Subscription : IDisposable
    {
        private Action? _dispose;
        public Subscription(Action dispose) => _dispose = dispose;
        public void Dispose()
        {
            _dispose?.Invoke();
            _dispose = null;
        }
    }
}
