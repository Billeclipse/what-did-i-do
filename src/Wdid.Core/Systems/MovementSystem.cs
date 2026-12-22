using Wdid.Core.Events;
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
    private const float NpcSubStep = 0.05f;

    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var mover = new BodyMover(ctx.Map);
        MovePlayer(ctx, ctx.State.Player, mover);
        foreach (var npc in ctx.State.Npcs) MoveNpc(ctx, npc);

        // Things in someone's pocket travel with them.
        foreach (var item in ctx.State.Items)
        {
            if (item.CarriedBy is not { } owner || owner == ActorIds.Player || item.Delivered) continue;
            foreach (var npc in ctx.State.Npcs)
                if (npc.Id == owner) item.Position = npc.Position;
        }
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
            UpdateBreath(ctx, p, exerting: false);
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
        else if (p.IsServing)
        {
            velocity = Vec2.Zero; // serving a request: standing still for a moment
        }
        else if (p.IsJumping)
        {
            velocity = p.JumpDirection * (cfg.JumpDistance / cfg.JumpSeconds);
        }
        else if (p.AutoPath is { } path)
        {
            velocity = Vec2.Zero;
            SkipPassedOrTakenNodes(ctx, p, path);
            if (p.AutoPathIndex >= path.Count)
            {
                p.AutoPath = null;
            }
            else
            {
                wantsRun = p.AutoRun && !p.Winded;
                var speed = wantsRun ? cfg.RunSpeed : cfg.WalkSpeed;
                var to = path[p.AutoPathIndex].Center - p.Position;
                velocity = to.Length <= speed * dt ? to / dt : to.Normalized() * speed; // the node counts once actually reached
            }
        }
        else
        {
            wantsRun = p.RunHeld && !p.Winded;
            velocity = p.MoveIntent * (wantsRun ? cfg.RunSpeed : cfg.WalkSpeed);
        }

        var jumping = p.IsJumping;
        var elevated = p.Elevated;
        bool Blocked(TileInfo t) => (!t.Walkable && !(t.Jumpable && (jumping || elevated))) || TrainTraffic.IsClosed(ctx, t);
        var oldPos = p.Position;
        bool BodyBlocked(Vec2 a, Vec2 b) => Bodies.WouldCollide(ctx, ActorIds.Player, a, b);
        var newPos = mover.Move(p.Position, velocity * dt, cfg.Radius, Blocked, BodyBlocked);
        if (!knockedBack) newPos = SlideAroundBodies(ctx, p, mover, velocity * dt, newPos, cfg.Radius, Blocked, BodyBlocked);
        var actual = (newPos - p.Position) / dt;
        p.Position = newPos;
        p.Velocity = actual.LengthSquared < 1e-6f ? Vec2.Zero : actual;
        if (!knockedBack && !velocity.IsZero) p.Facing = velocity.Normalized();

        if (p.AutoPath is { } walked && p.AutoPathIndex < walked.Count && Vec2.Distance(p.Position, walked[p.AutoPathIndex].Center) < 0.05f)
            p.AutoPathIndex++;
        UpdateAutopilotDetour(ctx, p, velocity, oldPos, newPos);
        UpdateBodyBlock(ctx, p, velocity, oldPos, newPos);
        if (jumping) UpdateJump(ctx, p);
        else if (knockedBack && p.KnockbackRemaining <= 0)
        {
            PlayerPlacement.Settle(ctx);
            if (p.AutoPath is not null && p.AutoGoal is { } goal)
            {
                // Pushed off the route: carry on towards the same goal from here.
                p.AutoPath = PlayerPathing.Plan(ctx, goal, avoidEveryone: false);
                p.AutoPathIndex = 0;
            }
        }
        else if (p.Elevated && !mover.Overlaps(p.Position, cfg.Radius, t => t.Jumpable)) p.Elevated = false;

        p.Running = wantsRun && p.IsMoving && !p.IsJumping && !knockedBack;
        UpdateBreath(ctx, p, exerting: p.Running || jumping);
        UpdateZone(ctx, p);
        CheckFare(ctx, p, oldPos);
        UpdateLinger(ctx, p);
        if (ctx.Tick % ctx.SampleTicks == 0) SampleBehaviour(ctx, p);
    }

    /// <summary>Running and jumping cost breath, anything else gives it back; an empty breath must fill up again before the next sprint.</summary>
    private static void UpdateBreath(WorldContext ctx, PlayerState p, bool exerting)
    {
        var cfg = ctx.Balance.Pressure;
        if (cfg.SprintSeconds <= 0) return;
        p.SprintSpent = Math.Clamp(p.SprintSpent + (exerting ? ctx.Dt / cfg.SprintSeconds : -ctx.Dt / cfg.SprintRecoverSeconds), 0f, 1f);
        if (p.SprintSpent >= 1f)
        {
            if (!p.Winded) ctx.RecordWorld(ActionTypes.OutOfBreath, ActorIds.Player);
            p.Winded = true;
        }
        else if (p.SprintSpent <= 0f) p.Winded = false;
    }

    private static readonly float[] SlideAngles = { 60f, -60f, 90f, -90f };

    /// <summary>
    /// After sliding round someone the player may already be past the next route node, or that node may be where a person
    /// stands still: never walk back to it — head for the following node instead.
    /// </summary>
    private static void SkipPassedOrTakenNodes(WorldContext ctx, PlayerState p, List<GridPos> path)
    {
        while (p.AutoPathIndex < path.Count - 1)
        {
            var node = path[p.AutoPathIndex].Center;
            var following = path[p.AutoPathIndex + 1].Center;
            var past = Vec2.Distance(p.Position, following) < Vec2.Distance(node, following);
            var taken = Bodies.NpcInTile(ctx, path[p.AutoPathIndex]) is { } occupant && (!occupant.HasPath || occupant.Speed <= 0);
            if (!past && !taken) return;
            p.AutoPathIndex++;
        }
    }

    /// <summary>
    /// The last step of a chase: straight at the target, stopped by walls and furniture (the NPC's circle never overlaps a
    /// non-walkable tile) and by bodies. Touching the target is the point, so it never counts as being blocked.
    /// </summary>
    private static void MoveNpcDirect(WorldContext ctx, NpcState npc, Vec2 target)
    {
        var to = target - npc.Position;
        var distance = to.Length;
        if (distance < 1e-3f)
        {
            npc.DirectStuckSeconds = 0;
            return;
        }

        var dir = to / distance;
        npc.Facing = dir;
        var mover = new BodyMover(ctx.Map);
        var radius = ctx.Balance.Collision.NpcRadius;
        var stepLength = MathF.Min(npc.Speed * ctx.Dt, distance);
        var moved = 0f;
        while (moved < stepLength - 1e-6f)
        {
            var piece = MathF.Min(NpcSubStep, stepLength - moved);
            var step = dir * piece;
            // Straight on if possible, else slide along the wall or furniture corner one axis at a time (x first,
            // deterministic): a corner between the chaser and its target must not stop it dead.
            if (!TryDirectStep(ctx, npc, mover, radius, step) &&
                !TryDirectStep(ctx, npc, mover, radius, new Vec2(step.X, 0)) &&
                !TryDirectStep(ctx, npc, mover, radius, new Vec2(0, step.Y))) break;
            moved += piece;
        }

        // No progress while still out of reach = wedged; NpcBehaviourSystem re-plans after a while. Standing in contact
        // with the target (waiting for the attack cooldown) is the point of the chase, not being stuck.
        var progress = distance - Vec2.Distance(npc.Position, target);
        var wedged = progress < stepLength * 0.2f && distance > ctx.Balance.States.AttackRange;
        npc.DirectStuckSeconds = wedged ? npc.DirectStuckSeconds + ctx.Dt : 0;
    }

    /// <summary>One sub-step of the direct chase if it keeps clear of solid tiles, other NPCs' tiles and bodies.</summary>
    private static bool TryDirectStep(WorldContext ctx, NpcState npc, BodyMover mover, float radius, Vec2 step)
    {
        if (step.LengthSquared < 1e-10f) return false;
        var candidate = npc.Position + step;
        var tile = GridPos.FromWorld(candidate);
        if (tile != GridPos.FromWorld(npc.Position) && Bodies.NpcInTile(ctx, tile, npc.Id) is not null) return false;
        if (mover.Overlaps(candidate, radius, t => !t.Walkable || TrainTraffic.IsClosed(ctx, t)) || Bodies.WouldCollide(ctx, npc.Id, npc.Position, candidate)) return false;
        npc.Position = candidate;
        return true;
    }

    /// <summary>
    /// Local steering for an NPC whose straight step hits a body: side-step at an angle (never into walls or another NPC's
    /// tile) and keep the path; the next tick heads for the path node again. Returns true if it moved.
    /// </summary>
    private static bool SlideNpc(WorldContext ctx, NpcState npc, Vec2 forward, float stepLength)
    {
        var mover = new BodyMover(ctx.Map);
        var radius = ctx.Balance.Collision.NpcRadius;
        var here = GridPos.FromWorld(npc.Position);
        foreach (var degrees in SlideAngles)
        {
            var dir = Vec2.FromAngle(forward.Angle + (degrees * MathF.PI / 180f));
            var candidate = npc.Position + (dir * stepLength);
            var tile = GridPos.FromWorld(candidate);
            if (!ctx.Map.IsWalkable(tile) || mover.Overlaps(candidate, radius, t => !t.Walkable || TrainTraffic.IsOffLimits(ctx, npc, t))) continue;
            if (tile != here && Bodies.NpcInTile(ctx, tile, npc.Id) is not null) continue;
            if (Bodies.WouldCollide(ctx, npc.Id, npc.Position, candidate)) continue;
            npc.Position = candidate;
            npc.BlockedSeconds += ctx.Dt * 0.5f; // still counts as being held up, so a detour comes eventually
            return true;
        }

        return false;
    }

    /// <summary>
    /// Local steering: if another body stopped most of the step, try sliding past it at an angle
    /// (deterministic order), keeping the variant that gets furthest without going backwards.
    /// </summary>
    private static Vec2 SlideAroundBodies(WorldContext ctx, PlayerState p, BodyMover mover, Vec2 delta, Vec2 reached,
        float radius, Func<TileInfo, bool> blocked, Func<Vec2, Vec2, bool> bodyBlocked)
    {
        var wanted = delta.Length;
        if (wanted <= 1e-6f || Vec2.Distance(reached, p.Position) >= wanted * 0.5f) return reached;
        if (Bodies.BlockerOf(ctx, ActorIds.Player, p.Position, p.Position + delta) is null) return reached;

        var best = reached;
        var bestGain = Vec2.Distance(reached, p.Position);
        var forward = delta / wanted;
        foreach (var degrees in SlideAngles)
        {
            var angle = forward.Angle + (degrees * MathF.PI / 180f);
            var candidate = mover.Move(p.Position, Vec2.FromAngle(angle) * wanted, radius, blocked, bodyBlocked);
            var moved = candidate - p.Position;
            if (Vec2.Dot(moved, forward) < -1e-4f) continue;
            if (moved.Length > bestGain + 1e-4f)
            {
                best = candidate;
                bestGain = moved.Length;
            }
        }

        return best;
    }

    /// <summary>Stuck behind someone on autopilot: detour around occupied tiles, or give up when the goal is right there.</summary>
    private static void UpdateAutopilotDetour(WorldContext ctx, PlayerState p, Vec2 wanted, Vec2 from, Vec2 reached)
    {
        if (p.AutoPath is null || p.AutoGoal is not { } goal || wanted.IsZero)
        {
            p.BlockedSeconds = 0;
            return;
        }

        if (Bodies.NpcInTile(ctx, goal) is { } occupant && (!occupant.HasPath || occupant.Speed <= 0) &&
            Vec2.Distance(p.Position, goal.Center) <= 1.5f)
        {
            p.AutoPath = null; // someone stands still on the goal: stop next to them instead of circling
            p.BlockedSeconds = 0;
            return;
        }

        if (ForwardProgress(wanted, from, reached) >= wanted.Length * ctx.Dt * 0.2f)
        {
            p.BlockedSeconds = 0;
            return;
        }

        p.BlockedSeconds += ctx.Dt;
        if (p.BlockedSeconds < ctx.Balance.Collision.BlockedRepathSeconds) return;
        p.BlockedSeconds = 0;
        if (Vec2.Distance(p.Position, goal.Center) <= 1.5f)
        {
            p.AutoPath = null; // the goal is right there but taken: stop next to it
            return;
        }

        // Walk around whoever is in the way; with no way round, keep waiting (calm NPCs step aside).
        if (PlayerPathing.Plan(ctx, goal, avoidEveryone: true) is { } detour)
        {
            p.AutoPath = detour;
            p.AutoPathIndex = 0;
        }
    }

    /// <summary>How far the step actually went in the wanted direction (sliding sideways is not progress).</summary>
    private static float ForwardProgress(Vec2 wanted, Vec2 from, Vec2 reached) => Vec2.Dot(reached - from, wanted.Normalized());

    /// <summary>Remembers who stopped the player's step (any movement mode), so NPCs standing in doorways can give way.</summary>
    private static void UpdateBodyBlock(WorldContext ctx, PlayerState p, Vec2 wanted, Vec2 from, Vec2 reached)
    {
        // Pressing against someone = the straight step hits their body (sliding sideways around them does not count as getting past).
        var blocker = wanted.IsZero || ForwardProgress(wanted, from, reached) >= wanted.Length * ctx.Dt * 0.8f
            ? null
            : Bodies.BlockerOf(ctx, ActorIds.Player, from, from + (wanted * ctx.Dt));
        p.BodyBlockedSeconds = blocker is not null && blocker == p.BodyBlockedBy ? p.BodyBlockedSeconds + ctx.Dt : blocker is null ? 0 : ctx.Dt;
        p.BodyBlockedBy = blocker;
    }

    private static void UpdateJump(WorldContext ctx, PlayerState p)
    {
        if (ctx.Map.TileAt(p.Position).HasTag(WellKnownTags.Barrier)) p.JumpCrossedBarrier = true;
        p.JumpRemaining -= ctx.Dt;
        if (p.JumpRemaining > 1e-6f) return;

        p.JumpRemaining = 0;
        PlayerPlacement.Settle(ctx);
        var tags = new List<string>();
        if (p.JumpCrossedBarrier) tags.Add(WellKnownTags.OverBarrier);
        if (p.Elevated && ctx.Map.TileAt(p.Position).HasTag(WellKnownTags.Furniture)) tags.Add(WellKnownTags.OntoFurniture);
        ctx.RecordPlayerAction(ActionTypes.Jump, tags);
    }

    /// <summary>
    /// Stepping into a ticket gate without having shown a ticket is recorded (and judged) as dodging the fare — once per
    /// passage: moving on from one gate tile to the next (gates stand side by side) is still the same dodge.
    /// </summary>
    private static void CheckFare(WorldContext ctx, PlayerState p, Vec2 from)
    {
        if (p.TicketChecked || p.IsJumping) return;
        var tile = GridPos.FromWorld(p.Position);
        var cameFrom = GridPos.FromWorld(from);
        if (tile == cameFrom || !ctx.Map.TileAt(tile).HasTag(WellKnownTags.Gate)) return;
        if (ctx.Map.TileAt(cameFrom).HasTag(WellKnownTags.Gate)) return;
        ctx.RecordPlayerAction(ActionTypes.DodgeFare);
        if (ctx.State.Npcs.Any(n => ctx.Lookup.Npcs[n.Id].ChecksTickets))
            ctx.Events.Publish(new HintShown(ctx.Tick, "No ticket shown — the inspector by the gates checks them (E)."));
    }

    private static void UpdateZone(WorldContext ctx, PlayerState p)
    {
        var zone = ctx.Map.TileAt(p.Position).ZoneId;
        if (zone == p.ZoneId)
        {
            p.ZoneSeconds += ctx.Dt;
            return;
        }

        p.ZoneId = zone;
        p.ZoneSeconds = 0;
        if (zone is null) return;
        ctx.RecordPlayerAction(ActionTypes.EnterZone, ctx.Map.Zone(zone)!.Tags);
        if (ctx.RoleOf(p.RoleId) is { } role && !role.HomeZones.Contains(zone) && !AlreadyOutOfPlace(ctx, role.Id, zone))
            ctx.RecordPlayerAction(ActionTypes.OutOfRoleZone, properties: new Dictionary<string, string>
            {
                ["target"] = role.Id, ["targetName"] = role.Name.ToLowerInvariant(),
            });
    }

    /// <summary>Whether this uniform was already noted in this zone during this stay (<see cref="Config.RolesConfig.OutOfPlaceOnce"/>).</summary>
    private static bool AlreadyOutOfPlace(WorldContext ctx, string roleId, string zone)
    {
        if (!ctx.Config.Roles!.OutOfPlaceOnce) return false;
        var records = ctx.Log.Records;
        for (var i = records.Count - 1; i >= 0 && records[i].Tick >= ctx.State.Layer.StartTick; i--)
            if (records[i].ActionType == ActionTypes.OutOfRoleZone && records[i].ZoneId == zone && records[i].Get("target") == roleId) return true;
        return false;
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

        // Pressing against someone to get past is not staring at them.
        if (nearest.Id == p.LingerNpcId) p.LingerSeconds += p.BodyBlockedBy == nearest.Id ? 0 : ctx.Dt;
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

        if (zone is not null && (zone.FlowX != 0 || zone.FlowY != 0) && p.IsMoving && p.BodyBlockedBy is null)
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
        if (!npc.HasPath || npc.Speed <= 0)
        {
            npc.BlockedSeconds = 0;
            npc.BlockedBy = null;
            if (npc.Speed > 0 && npc.DirectTarget is { } direct) MoveNpcDirect(ctx, npc, direct);
            else npc.DirectStuckSeconds = 0;
            return;
        }

        npc.DirectStuckSeconds = 0;
        var next = npc.Path[npc.PathIndex];
        var target = next.Center;
        var to = target - npc.Position;
        var distance = to.Length;
        if (distance > 1e-4f) npc.Facing = to / distance;
        var stepLength = MathF.Min(npc.Speed * ctx.Dt, distance);

        if (next != GridPos.FromWorld(npc.Position) && TrainTraffic.IsOffLimits(ctx, npc, ctx.Map.TileAt(next)))
        {
            npc.BlockedBy = null; // waits at the platform edge; nobody has to give way for that
            npc.BlockedSeconds += ctx.Dt;
            return;
        }

        // Grid rule: never head into a tile another NPC stands in. Body rule: never push into anyone
        // (sub-stepped so an NPC can close in right up to contact, which is what makes attacks possible).
        var currentTile = GridPos.FromWorld(npc.Position);
        var moved = 0f;
        var occupant = next == currentTile ? null : Bodies.NpcInTile(ctx, next, npc.Id);
        npc.BlockedBy = occupant?.Id;
        if (occupant is null)
        {
            var dir = distance > 1e-4f ? to / distance : Vec2.Zero;
            while (moved < stepLength - 1e-6f)
            {
                var piece = MathF.Min(NpcSubStep, stepLength - moved);
                var candidate = npc.Position + (dir * piece);
                var blocker = Bodies.BlockerOf(ctx, npc.Id, npc.Position, candidate);
                if (blocker is not null)
                {
                    npc.BlockedBy = blocker;
                    break;
                }

                npc.Position = candidate;
                moved += piece;
            }
        }

        if (moved <= 1e-6f && distance > 1e-4f)
        {
            if (occupant is null && SlideNpc(ctx, npc, to / distance, stepLength)) return;
            npc.BlockedSeconds += ctx.Dt;
            return;
        }

        if (moved >= distance - 1e-5f)
        {
            npc.Position = target;
            npc.PathIndex++;
        }

        npc.BlockedSeconds = 0;
        npc.BlockedBy = null;
    }
}
