using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Works out which Projections can see the player this tick (vision cone + grid line of sight) and how strongly
/// (closer = stronger). A hidden player cannot be seen. Hearing is evaluated per anomaly in <see cref="SuspicionSystem"/>.
/// </summary>
public sealed class PerceptionSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var player = ctx.State.Player;
        foreach (var npc in ctx.State.Npcs)
        {
            npc.EyePosition = npc.Position;
            npc.EyeFacing = npc.Facing;
            (npc.EyeRange, npc.EyeHalfAngle) = Vision(ctx, npc.Position);
            var strength = player.Hidden ? 0f : VisionStrength(ctx, npc.Position, npc.Facing, player.Position);
            var sees = strength > 0;
            if (sees && !npc.SeesPlayer && npc.Mood is NpcMood.Hostile or NpcMood.Searching)
                ctx.Events.Publish(new PlayerSpotted(ctx.Tick, npc.Id));
            npc.SeesPlayer = sees;
            npc.UnseenSeconds = sees ? 0 : npc.UnseenSeconds + ctx.Dt;
            if (sees) npc.LastKnownPlayerPosition = player.Position;
            ctx.Frame.SightOfPlayer[npc.Id] = strength;
        }
    }

    /// <summary>
    /// Perception strength (0..VisionStrength) of something at <paramref name="target"/> seen from an eye; 0 if outside the
    /// cone, out of range or behind an opaque tile.
    /// </summary>
    public static float VisionStrength(WorldContext ctx, Vec2 eye, Vec2 facing, Vec2 target)
    {
        var cfg = ctx.Balance.Perception;
        var (range, halfAngle) = Vision(ctx, eye);
        if (!ctx.Sight.CanSee(eye, facing, target, range, halfAngle)) return 0;
        var distance = Vec2.Distance(eye, target);
        return cfg.VisionStrength * (1f - (cfg.VisionFalloff * Math.Clamp(distance / range, 0f, 1f)));
    }

    /// <summary>
    /// How strongly an NPC sees a place from where it looked this tick (its eye position and facing, as drawn): used for acts
    /// seen although the player is hidden, like changing clothes in a hiding spot.
    /// </summary>
    public static float SightOfPlace(WorldContext ctx, NpcState npc, Vec2 place) =>
        VisionStrength(ctx, npc.EyePosition, npc.EyeFacing, place);

    /// <summary>Vision range and half-angle of someone looking from <paramref name="eye"/> (busy zones widen them).</summary>
    public static (float Range, float HalfAngle) Vision(WorldContext ctx, Vec2 eye)
    {
        var cfg = ctx.Balance.Perception;
        var zone = ctx.Map.ZoneAt(eye);
        var rangeScale = zone?.VisionRangeScale ?? 1f;
        var angleScale = zone?.VisionAngleScale ?? 1f;
        return (cfg.VisionRange * rangeScale, MathF.Min(179f, cfg.VisionHalfAngleDegrees * angleScale));
    }
}
