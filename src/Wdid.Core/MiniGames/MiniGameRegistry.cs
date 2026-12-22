using Wdid.Core.Config;

namespace Wdid.Core.MiniGames;

/// <summary>
/// Maps mini-game ids to factories. Adding a game = writing an <see cref="IMiniGame"/> and registering it here
/// (or in a custom registry passed to the world); nothing else changes.
/// </summary>
public sealed class MiniGameRegistry
{
    private readonly List<string> _ids = new();
    private readonly Dictionary<string, Func<IMiniGame>> _factories = new();

    /// <summary>Registered ids, in registration order (the order matters for deterministic random picks).</summary>
    public IReadOnlyList<string> Ids => _ids;

    public void Register(string id, Func<IMiniGame> factory)
    {
        if (_factories.ContainsKey(id)) throw new ArgumentException($"Mini-game '{id}' is already registered.", nameof(id));
        _ids.Add(id);
        _factories[id] = factory;
    }

    public IMiniGame Create(string id) =>
        _factories.TryGetValue(id, out var f) ? f() : throw new KeyNotFoundException($"Unknown mini-game '{id}'.");

    /// <summary>The three prototype games: Breathe, Totem, Kick.</summary>
    public static MiniGameRegistry CreateDefault(MiniGamesConfig config)
    {
        var registry = new MiniGameRegistry();
        registry.Register(BreatheGame.GameId, () => new BreatheGame(config.Breathe));
        registry.Register(TotemGame.GameId, () => new TotemGame(config.Totem));
        registry.Register(KickGame.GameId, () => new KickGame(config.Kick));
        return registry;
    }
}
