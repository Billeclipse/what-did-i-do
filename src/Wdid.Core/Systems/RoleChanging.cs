using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Putting a uniform on or taking it off, run in the hiding stage: hidden at a uniform spot the player asks to change, and
/// after <see cref="RolesConfig.ChangeSeconds"/> still hidden there the role is theirs (or gone). Hiding does not hide the
/// change: whoever sees the spot when it completes sees it (a heavy act, judged and perceived like any other) and knows
/// the disguise from then on. Leaving the spot cancels the change.
/// </summary>
public static class RoleChanging
{
    /// <summary>Remaining time below which a change counts as finished (float steps never land exactly on zero).</summary>
    private const float Done = 1e-4f;

    /// <summary>Handles this tick's change request and advances a change in progress.</summary>
    public static void Update(WorldContext ctx)
    {
        var player = ctx.State.Player;
        if (player.IsChanging && !player.Hidden) Cancel(player);
        if (ctx.Frame.ChangeRoleRequested)
        {
            Request(ctx, player);
            return;
        }

        if (!player.IsChanging) return;
        player.ChangeRemaining -= ctx.Dt;
        if (player.ChangeRemaining <= Done) Complete(ctx, player);
    }

    /// <summary>A collapse or a forced exit interrupts the change: nothing changes hands.</summary>
    public static void Cancel(PlayerState player)
    {
        player.ChangingTo = null;
        player.ChangeRemaining = 0;
    }

    private static void Request(WorldContext ctx, PlayerState player)
    {
        if (ctx.Config.Roles is not { } roles || player.IsChanging) return;
        if (!player.Hidden || player.HidingSpotId is not { } spotId)
        {
            Refuse(ctx, "Hide where a uniform lies to change into it.");
            return;
        }

        var uniform = roles.Roles.FirstOrDefault(r => r.UniformSpots.Contains(spotId));
        if (player.RoleId is not null)
        {
            if (uniform is null)
            {
                Refuse(ctx, "There is nowhere to leave the uniform here — find a uniform spot.");
                return;
            }

            player.ChangingTo = ""; // taking it off
        }
        else if (uniform is null)
        {
            Refuse(ctx, "There is no uniform here — this is only a place to hide.");
            return;
        }
        else player.ChangingTo = uniform.Id;

        player.ChangeRemaining = roles.ChangeSeconds;
    }

    private static void Complete(WorldContext ctx, PlayerState player)
    {
        var spotId = player.HidingSpotId!;
        var target = player.ChangingTo is { Length: > 0 } id ? id : null;
        var previous = player.RoleId;
        Cancel(player);

        // Whoever can see the spot right now sees the change; the same sight test perceives the act below.
        var witnesses = ctx.State.Npcs
            .Where(n => !ctx.Lookup.Npcs[n.Id].Contact && PerceptionSystem.SightOfPlace(ctx, n, player.Position) > 0)
            .ToList();
        ctx.RecordPlayerAction(ActionTypes.ChangeClothes, new[] { WellKnownTags.ThroughCover }, new Dictionary<string, string>
        {
            ["target"] = spotId,
            ["targetName"] = ctx.Lookup.NameOf(spotId),
            ["to"] = target ?? "",
        });
        foreach (var witness in witnesses) witness.KnowsDisguise = true;

        player.RoleId = target;
        ctx.Events.Publish(new RoleChanged(ctx.Tick, target, previous, witnesses.Select(w => w.Id).ToList()));
        var name = ctx.RoleOf(target ?? previous)?.Name.ToLowerInvariant() ?? "someone else";
        Hint(ctx, target is null ? $"You took off the {name}'s uniform." : $"You are a {name} now.");
    }

    /// <summary>E next to a uniform without hiding: nothing else was in reach, so say what is missing.</summary>
    public static void RefuseOutside(WorldContext ctx)
    {
        if (ctx.Config.Roles is not { } roles) return;
        var here = ctx.Config.Level.HidingSpots.FirstOrDefault(s =>
            Vec2.Distance(new GridPos(s.X, s.Y).Center, ctx.State.Player.Position) <= ctx.Balance.Hiding.HideRange && roles.Roles.Any(r => r.UniformSpots.Contains(s.Id)));
        if (here is not null) Refuse(ctx, "Not out here in the open — hide first (H), then change (E).");
    }

    private static void Refuse(WorldContext ctx, string text) => ctx.Events.Publish(new UniformRefused(ctx.Tick, text));

    private static void Hint(WorldContext ctx, string text) => ctx.Events.Publish(new HintShown(ctx.Tick, text));
}
