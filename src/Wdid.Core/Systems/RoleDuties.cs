using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// The duties of a worn role, run in the behaviour stage (after perception, so a request needs the requester to see the
/// player): someone the role serves who sees the player nearby in a home zone may ask for something; serving takes a
/// moment of standing still; a request left until it runs out becomes the act <c>ignore_duty</c>, which the requester
/// always perceives and the role's real staff notice whenever they can see the player. At most one request is open;
/// after it closes the next one waits out a cooldown. Without a role, or without duties in the data, nothing happens
/// (and no random number is drawn, so runs without roles are unchanged).
/// </summary>
public static class RoleDuties
{
    /// <summary>Action property naming the NPC who perceives the act whether it looks or not.</summary>
    public const string RequesterKey = "requester";

    /// <summary>Remaining time below which a timer counts as run out (float steps never land exactly on zero).</summary>
    private const float Done = 1e-4f;

    /// <summary>Advances serving, the open request and the cooldown, then lets a requester ask if one may.</summary>
    public static void Update(WorldContext ctx)
    {
        if (ctx.Config.Roles?.Duty is not { } duty) return;
        var player = ctx.State.Player;
        if (player.DutyCooldown > 0)
        {
            player.DutyCooldown -= ctx.Dt;
            if (player.DutyCooldown <= Done) player.DutyCooldown = 0;
        }
        if (player.DutyRequesterId is { } requester)
        {
            if (player.IsServing)
            {
                player.ServeRemaining -= ctx.Dt;
                if (player.ServeRemaining <= Done) Serve(ctx, player, duty, requester);
            }
            else
            {
                player.DutyRemaining -= ctx.Dt;
                if (player.DutyRemaining <= Done) Miss(ctx, player, duty, requester);
            }

            return;
        }

        TryRaise(ctx, player, duty);
    }

    /// <summary>
    /// Starts serving if a request is open and its requester stands within reach (E). Returns true when it did, so the
    /// interaction is used up.
    /// </summary>
    public static bool TryStartServing(WorldContext ctx)
    {
        var player = ctx.State.Player;
        if (ctx.Config.Roles?.Duty is not { } duty || player.DutyRequesterId is not { } id || player.IsServing) return false;
        if (ctx.State.Npcs.FirstOrDefault(n => n.Id == id) is not { } requester) return false;
        if (Vec2.Distance(requester.Position, player.Position) > duty.ServeRange) return false;
        player.ServeRemaining = duty.ServeSeconds;
        player.AutoPath = null;
        player.MoveIntent = Vec2.Zero;
        ctx.Frame.Interactions.Add(id);
        return true;
    }

    /// <summary>A collapse or a new layer ends any request: the town that asked is gone or rewound.</summary>
    public static void Clear(PlayerState player)
    {
        player.DutyRequesterId = null;
        player.DutyRemaining = 0;
        player.ServeRemaining = 0;
        player.DutyCooldown = 0;
    }

    /// <summary>
    /// Whether NPC <paramref name="npcId"/> is real staff of <paramref name="roleId"/> (they watch the new colleague closely and
    /// always notice a duty left undone).
    /// </summary>
    public static bool IsRealStaff(WorldContext ctx, string npcId, string? roleId) =>
        ctx.RoleOf(roleId) is { } role && role.RealStaff.Contains(npcId);

    /// <summary>
    /// How strongly an NPC sees <paramref name="place"/> if it turns to look: vision range and line of sight count, the
    /// direction it faces does not (staff notice a colleague's lapse whichever way they were facing).
    /// </summary>
    public static float SightAnyDirection(WorldContext ctx, NpcState npc, Vec2 place)
    {
        var towards = place - npc.EyePosition;
        if (towards.IsZero) return ctx.Balance.Perception.VisionStrength;
        return PerceptionSystem.VisionStrength(ctx, npc.EyePosition, towards.Normalized(), place);
    }

    private static void TryRaise(WorldContext ctx, PlayerState player, DutyConfig duty)
    {
        if (player.DutyCooldown > 0 || player.Hidden || player.IsChanging || player.KnockbackRemaining > 0) return;
        if (ctx.RoleOf(player.RoleId) is not { Requesters.Count: > 0 } role) return;
        if (player.ZoneId is not { } zone || !role.HomeZones.Contains(zone)) return;

        NpcState? nearest = null;
        var nearestDistance = float.MaxValue;
        foreach (var npc in ctx.State.Npcs)
        {
            if (!role.Requesters.Contains(npc.Id) || npc.KnowsDisguise) continue; // nobody asks a waiter they know is not one
            if (npc.Mood is not (NpcMood.Friendly or NpcMood.Uneasy)) continue;
            if (!ctx.Frame.SightOfPlayer.TryGetValue(npc.Id, out var sight) || sight <= 0) continue;
            var distance = Vec2.Distance(npc.Position, player.Position);
            if (distance > duty.RequestRadius || distance >= nearestDistance) continue;
            nearest = npc;
            nearestDistance = distance;
        }

        if (nearest is null || !ctx.Random.Chance(duty.RequestChancePerSecond * ctx.Dt)) return;
        player.DutyRequesterId = nearest.Id;
        player.DutyRemaining = duty.Seconds;
        ctx.RecordWorld(ActionTypes.DutyRequest, nearest.Id, new Dictionary<string, string> { ["role"] = role.Id });
        ctx.Events.Publish(new DutyRequested(ctx.Tick, nearest.Id, duty.Seconds));
        var what = ctx.Lookup.NameOf(nearest.Id);
        ctx.Events.Publish(new HintShown(ctx.Tick, $"{what} waves for the {role.Name.ToLowerInvariant()} — serve them (E next to them)."));
    }

    private static void Serve(WorldContext ctx, PlayerState player, DutyConfig duty, string requester)
    {
        Close(player, duty);
        ctx.RecordPlayerAction(ActionTypes.ServeDuty, properties: Target(ctx, requester, perceivedBy: false));
        ctx.Events.Publish(new DutyClosed(ctx.Tick, requester, Served: true));
    }

    private static void Miss(WorldContext ctx, PlayerState player, DutyConfig duty, string requester)
    {
        Close(player, duty);
        ctx.RecordPlayerAction(ActionTypes.IgnoreDuty, new[] { WellKnownTags.StaffNotice }, Target(ctx, requester, perceivedBy: true));
        ctx.Events.Publish(new DutyClosed(ctx.Tick, requester, Served: false));
    }

    private static void Close(PlayerState player, DutyConfig duty)
    {
        player.DutyRequesterId = null;
        player.DutyRemaining = 0;
        player.ServeRemaining = 0;
        player.DutyCooldown = duty.CooldownSeconds;
    }

    private static Dictionary<string, string> Target(WorldContext ctx, string requester, bool perceivedBy)
    {
        var props = new Dictionary<string, string> { ["target"] = requester, ["targetName"] = ctx.Lookup.NameOf(requester) };
        if (perceivedBy) props[RequesterKey] = requester;
        return props;
    }
}
