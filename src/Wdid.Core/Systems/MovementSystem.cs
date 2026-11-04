using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Moves the player (walk/run, autopilot, jump, knock-back) and the Projections (along their paths),
/// and samples continuous player behaviour (running, standing on tables, lingering…) into action records.
/// </summary>
public sealed class MovementSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var mover = new BodyMover(ctx.Map);
        MovePlayer(ctx, ctx.State.Player, mover);
        foreach (var npc in ctx.State.Npcs) MoveNpc(ctx, npc);
    }

    private static void MovePlayer(WorldContext ctx, PlayerState p, BodyMover mover)
    {
        var cfg = ctx.Balance.Player;
        var dt = ctx.Dt;
        if (p.Hidden)
        {
            p.Velocity = Vec2.Zero;
            p.Running = false;
            p.LingerNpcId = null;
            p.LingerSeconds = 0;
            p.HiddenSeconds += dt;
            return;
        }

        var wantsRun = false;
        Vec2 velocity;
        var knockedBack = p.KnockbackRemaining > 0;
        if (knockedBack)
        {
            velocity = p.KnockbackVelocity;
            p.KnockbackRemaining = MathF.Max(0, p.KnockbackRemaining - dt);
        }
        else if (p.IsJumping)
        {
            velocity = p.JumpDirection * (cfg.JumpDistance / cfg.JumpSeconds);
        }
        else if (p.AutoPath is { } path)
        {
            velocity = Vec2.Zero;
            if (p.AutoPathIndex >= path.Count)
            {
                p.AutoPath = null;
            }
            else
            {
                var speed = p.AutoRun ? cfg.RunSpeed : cfg.WalkSpeed;
                var to = path[p.AutoPathIndex].Center - p.Position;
                if (to.Length <= speed * dt)
                {
                    velocity = to / dt;
                    p.AutoPathIndex++;
                }
                else
                {
                    velocity = to.Normalized() * speed;
                }

                wantsRun = p.AutoRun;
            }
        }
        else
        {
            velocity = p.MoveIntent * (p.RunHeld ? cfg.RunSpeed : cfg.WalkSpeed);
            wantsRun = p.RunHeld;
        }

        var jumping = p.IsJumping;
        var elevated = p.Elevated;
        bool Blocked(TileInfo t) => !t.Walkable && !(t.Jumpable && (jumping || elevated));
        var newPos = mover.Move(p.Position, velocity * dt, cfg.Radius, Blocked);
        var actual = (newPos - p.Position) / dt;
        p.Position = newPos;
        p.Velocity = actual.LengthSquared < 1e-6f ? Vec2.Zero : actual;
        if (!knockedBack && !velocity.IsZero) p.Facing = velocity.Normalized();

        if (jumping) UpdateJump(ctx, p, mover);
        else if (p.Elevated && !mover.Overlaps(p.Position, cfg.Radius, t => t.Jumpable)) p.Elevated = false;

        p.Running = wantsRun && p.IsMoving && !p.IsJumping && !knockedBack;
        UpdateZone(ctx, p);
        UpdateLinger(ctx, p);
        if (ctx.Tick % ctx.SampleTicks == 0) SampleBehaviour(ctx, p);
    }

    private static void UpdateJump(WorldContext ctx, PlayerState p, BodyMover mover)
    {
        if (ctx.Map.TileAt(p.Position).HasTag(WellKnownTags.Barrier)) p.JumpCrossedBarrier = true;
        p.JumpRemaining -= ctx.Dt;
        if (p.JumpRemaining > 1e-6f) return;

        p.JumpRemaining = 0;
        p.Elevated = mover.Overlaps(p.Position, ctx.Balance.Player.Radius, t => t.Jumpable);
        var tags = new List<string>();
        if (p.JumpCrossedBarrier) tags.Add(WellKnownTags.OverBarrier);
        if (p.Elevated && ctx.Map.TileAt(p.Position).HasTag(WellKnownTags.Furniture)) tags.Add(WellKnownTags.OntoFurniture);
        ctx.RecordPlayerAction(ActionTypes.Jump, tags);
    }

    private static void UpdateZone(WorldContext ctx, PlayerState p)
    {
        var zone = ctx.Map.TileAt(p.Position).ZoneId;
        if (zone == p.ZoneId) return;
        p.ZoneId = zone;
        if (zone is null) return;
        ctx.RecordPlayerAction(ActionTypes.EnterZone, ctx.Map.Zone(zone)!.Tags);
    }

    private static void UpdateLinger(WorldContext ctx, PlayerState p)
    {
        var radius = ctx.Balance.Actions.LingerRadius;
        var facingDot = ctx.Balance.Actions.LingerFacingDot;
        var nearest = ctx.State.Npcs
            .Where(n => !ctx.Lookup.Npcs[n.Id].Contact && Vec2.Distance(n.Position, p.Position) <= radius &&
                        Vec2.Dot(p.Facing, (n.Position - p.Position).Normalized()) >= facingDot)
            .OrderBy(n => Vec2.Distance(n.Position, p.Position))
            .FirstOrDefault();
        if (nearest is null)
        {
            p.LingerNpcId = null;
            p.LingerSeconds = 0;
            return;
        }

        if (nearest.Id == p.LingerNpcId) p.LingerSeconds += ctx.Dt;
        else
        {
            p.LingerNpcId = nearest.Id;
            p.LingerSeconds = 0;
        }
    }

    private static void SampleBehaviour(WorldContext ctx, PlayerState p)
    {
        var sampling = ctx.Balance.Actions;
        if (p.Running) ctx.RecordPlayerAction(ActionTypes.Run);

        var zone = ctx.Map.Zone(p.ZoneId);
        if (zone is not null && zone.Tags.Any(sampling.SampledZoneTags.Contains))
            ctx.RecordPlayerAction(ActionTypes.InZone, zone.Tags);

        if (p.Elevated && !p.IsJumping && ctx.Map.TileAt(p.Position).HasTag(WellKnownTags.Furniture))
            ctx.RecordPlayerAction(ActionTypes.OnFurniture);

        if (zone is not null && (zone.FlowX != 0 || zone.FlowY != 0) && p.IsMoving)
        {
            var flow = new Vec2(zone.FlowX, zone.FlowY).Normalized();
            if (Vec2.Dot(p.Velocity.Normalized(), flow) < sampling.AgainstFlowDot) ctx.RecordPlayerAction(ActionTypes.AgainstFlow);
        }

        if (p.LingerNpcId is { } npcId && p.LingerSeconds >= sampling.LingerSeconds)
        {
            ctx.RecordPlayerAction(ActionTypes.Linger, properties: new Dictionary<string, string>
            {
                ["target"] = npcId, ["targetName"] = ctx.Lookup.NameOf(npcId),
            });
        }
    }

    private static void MoveNpc(WorldContext ctx, NpcState npc)
    {
        if (!npc.HasPath || npc.Speed <= 0) return;
        var target = npc.Path[npc.PathIndex].Center;
        var to = target - npc.Position;
        var distance = to.Length;
        var stepLength = npc.Speed * ctx.Dt;
        if (distance > 1e-4f) npc.Facing = to / distance;
        if (distance <= stepLength)
        {
            npc.Position = target;
            npc.PathIndex++;
        }
        else
        {
            npc.Position += to / distance * stepLength;
        }
    }
}
