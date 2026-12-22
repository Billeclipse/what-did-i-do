using Wdid.Core.Events;
using Wdid.Core.MiniGames;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Runs calm-down mini-games while the player is hidden and the dream needs calming: starts a random game (never the
/// same twice in a row), feeds it inputs and ticks, and applies the calming effect on success.
/// **Failure has no effect** besides the failure counter (and the time that passed while playing).
/// </summary>
public sealed class MiniGameSystem : IWorldSystem
{
    private readonly MiniGameRegistry _registry;

    public MiniGameSystem(MiniGameRegistry registry) => _registry = registry;

    /// <summary>The games this system can start.</summary>
    public MiniGameRegistry Registry => _registry;

    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var session = ctx.State.MiniGames;
        if (!ctx.State.Player.Hidden)
        {
            session.ActiveGameId = null;
            session.ActiveGameState = null;
            return;
        }

        if (session.ActiveGameId is null)
        {
            if (!NeedsCalming(ctx)) return;
            session.Cooldown -= ctx.Dt;
            if (session.Cooldown <= 0) StartGame(ctx, session);
            return;
        }

        var game = Restore(session)!;
        foreach (var input in ctx.Frame.MiniGameInputs)
        {
            if (game.Status != MiniGameStatus.Running) break;
            game.Apply(input);
        }

        if (game.Status == MiniGameStatus.Running) game.Tick(ctx.Dt);
        session.ActiveGameState = game.SaveState();
        if (game.Status != MiniGameStatus.Running) Finish(ctx, session, game);
    }

    /// <summary>Re-creates the active game from its saved state (for views and auto-players), or null.</summary>
    public IMiniGame? Restore(MiniGameSessionState session)
    {
        if (session.ActiveGameId is null || session.ActiveGameState is null) return null;
        var game = _registry.Create(session.ActiveGameId);
        game.LoadState(session.ActiveGameState);
        return game;
    }

    /// <summary>Mini-games only start while something is still unsettled.</summary>
    public static bool NeedsCalming(WorldContext ctx) =>
        ctx.State.Dream.Tension >= 1f || ctx.State.Npcs.Any(n => n.Mood != NpcMood.Friendly);

    private void StartGame(WorldContext ctx, MiniGameSessionState session)
    {
        var candidates = _registry.Ids.Where(id => id != session.LastGameId).ToList();
        if (candidates.Count == 0) candidates = _registry.Ids.ToList();
        var id = candidates[ctx.Random.NextInt(0, candidates.Count)];
        var game = _registry.Create(id);
        game.Start(ctx.Random.NextInt(0, int.MaxValue));
        session.ActiveGameId = id;
        session.ActiveGameState = game.SaveState();
        ctx.Events.Publish(new MiniGameStarted(ctx.Tick, id));
    }

    private static void Finish(WorldContext ctx, MiniGameSessionState session, IMiniGame game)
    {
        session.ActiveGameId = null;
        session.ActiveGameState = null;
        session.LastGameId = game.Id;
        session.Cooldown = ctx.Balance.Calming.RestSeconds;
        var props = new Dictionary<string, string> { ["game"] = game.Id };
        if (game.Status == MiniGameStatus.Succeeded)
        {
            session.Won++;
            session.SessionSuccesses++;
            CalmingEffect.Apply(ctx);
            ctx.RecordWorld(ActionTypes.MiniGameWon, ActorIds.Player, props);
            ctx.Events.Publish(new MiniGameSucceeded(ctx.Tick, game.Id));
        }
        else
        {
            session.Failed++;
            ctx.RecordWorld(ActionTypes.MiniGameLost, ActorIds.Player, props);
            ctx.Events.Publish(new MiniGameFailed(ctx.Tick, game.Id));
        }
    }
}
