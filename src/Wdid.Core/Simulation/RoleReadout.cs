using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;

namespace Wdid.Core.Simulation;

/// <summary>
/// What a player should be able to <em>see</em> about the role they wear, kept up to date once per tick so every view
/// draws the same answer and none re-derives it per frame: the worn role, a change of clothes in progress (where and how
/// far), the open duty request (who, how long is left, the moment it was raised), serving, how the last request ended,
/// and which Projections are real staff of which role (they wear its uniform). Everything comes from the world state and
/// the tick's own events (<see cref="DutyRequested"/>, <see cref="DutyClosed"/>, <see cref="RoleChanged"/>); it adds
/// nothing to <see cref="WorldState"/>, so saves and recordings are unchanged. Allocates only when the town or its
/// config is replaced (a new layer).
/// </summary>
public sealed class RoleReadout
{
    private readonly World _world;
    private readonly Dictionary<string, int> _index = new();
    private List<NpcState>? _npcs;
    private NpcState? _first;
    private string? _closedId;
    private GameConfig? _config;
    private RoleConfig?[] _staffRole = Array.Empty<RoleConfig?>();

    public RoleReadout(World world)
    {
        _world = world;
        Rebuild();
        Read();
    }

    /// <summary>The role the player wears, or null.</summary>
    public RoleConfig? Role { get; private set; }

    /// <summary>True while the player is changing clothes (putting a uniform on or taking it off).</summary>
    public bool Changing { get; private set; }

    /// <summary>The role being put on while changing, or null when the current one is being taken off.</summary>
    public RoleConfig? ChangingTo { get; private set; }

    /// <summary>0 → 1 over the change (0 when not changing).</summary>
    public float ChangeProgress { get; private set; }

    /// <summary>Centre of the uniform spot the change happens at (valid while <see cref="Changing"/>).</summary>
    public Vec2 ChangeSpot { get; private set; }

    /// <summary>Index in <c>WorldState.Npcs</c> of whoever waits to be served, or -1.</summary>
    public int RequesterIndex { get; private set; } = -1;

    /// <summary>Seconds left to serve the open request (0 when none).</summary>
    public float DutyRemaining { get; private set; }

    /// <summary>Share of the duty time still left: 1 when raised → 0 when it counts as ignored (0 when none).</summary>
    public float DutyLeft { get; private set; }

    /// <summary>Seconds since the open request was raised (0 when none): views ring the bell from this.</summary>
    public float DutyAge { get; private set; }

    /// <summary>0 → 1 while serving the open request; 0 otherwise.</summary>
    public float ServeProgress { get; private set; }

    /// <summary>Tick the latest request was raised; -1 = none yet.</summary>
    public long RequestTick { get; private set; } = -1;

    /// <summary>Tick the latest request ended (served or ignored); -1 = none yet.</summary>
    public long ClosedTick { get; private set; } = -1;

    /// <summary>Index of whoever the latest closed request was from (-1 if they are gone).</summary>
    public int ClosedIndex { get; private set; } = -1;

    /// <summary>Whether the latest closed request was served (false: ignored).</summary>
    public bool ClosedServed { get; private set; }

    /// <summary>Tick the latest change of clothes completed; -1 = none yet.</summary>
    public long ChangedTick { get; private set; } = -1;

    /// <summary>The role of which the Projection at this index is real staff (it wears that uniform), or null.</summary>
    public RoleConfig? StaffRoleOf(int npcIndex) => npcIndex >= 0 && npcIndex < _staffRole.Length ? _staffRole[npcIndex] : null;

    /// <summary>Call exactly once after every <see cref="World.Tick"/>. Allocates nothing on an ordinary tick.</summary>
    public void Update() => Update(_world.LastTickEvents);

    /// <summary>As <see cref="Update()"/>, with the tick's events passed in (tests).</summary>
    public void Update(IReadOnlyList<IWorldEvent> events)
    {
        if (!ReferenceEquals(_npcs, _world.State.Npcs) || !ReferenceEquals(_config, _world.Config)) Rebuild();
        for (var i = 0; i < events.Count; i++)
        {
            switch (events[i])
            {
                case DutyRequested requested:
                    RequestTick = requested.Tick;
                    break;
                case DutyClosed closed:
                    ClosedTick = closed.Tick;
                    ClosedServed = closed.Served;
                    _closedId = closed.NpcId;
                    ClosedIndex = _index.TryGetValue(closed.NpcId, out var c) ? c : -1;
                    break;
                case RoleChanged changed:
                    ChangedTick = changed.Tick;
                    break;
            }
        }

        Read();
    }

    /// <summary>
    /// A new layer replaces the Projections and the composed config (its real staff, its duty times); the train only
    /// brings or takes a few people, which ends nothing that was going on.
    /// </summary>
    private void Rebuild()
    {
        var npcs = _world.State.Npcs;
        var first = npcs.Count > 0 ? npcs[0] : null;
        if (first is null || !ReferenceEquals(_first, first) || !ReferenceEquals(_config, _world.Config))
        {
            RequestTick = ClosedTick = ChangedTick = -1;
            _closedId = null;
        }

        _first = first;
        _npcs = npcs;
        _config = _world.Config;
        _index.Clear();
        if (_staffRole.Length < npcs.Count) _staffRole = new RoleConfig?[npcs.Count];
        Array.Clear(_staffRole);
        for (var i = 0; i < npcs.Count; i++)
        {
            _index[npcs[i].Id] = i;
            if (_config.Roles is not { } roles) continue;
            foreach (var role in roles.Roles)
            {
                if (!role.RealStaff.Contains(npcs[i].Id)) continue;
                _staffRole[i] = role;
                break;
            }
        }

        ClosedIndex = _closedId is not null && _index.TryGetValue(_closedId, out var c) ? c : -1;
    }

    private void Read()
    {
        var player = _world.State.Player;
        var roles = _config!.Roles;
        Role = Find(roles, player.RoleId);
        Changing = player.IsChanging;
        ChangingTo = Changing ? Find(roles, player.ChangingTo) : null;
        ChangeProgress = Changing && roles is { ChangeSeconds: > 0 }
            ? Math.Clamp(1f - (player.ChangeRemaining / roles.ChangeSeconds), 0f, 1f)
            : 0f;
        ChangeSpot = Changing ? SpotCentre(player.HidingSpotId) ?? player.Position : default;

        var duty = roles?.Duty;
        RequesterIndex = player.DutyRequesterId is { } id && _index.TryGetValue(id, out var r) ? r : -1;
        var open = RequesterIndex >= 0 && duty is { Seconds: > 0 };
        DutyRemaining = open ? player.DutyRemaining : 0f;
        DutyLeft = open ? Math.Clamp(player.DutyRemaining / duty!.Seconds, 0f, 1f) : 0f;
        DutyAge = open ? Math.Max(0f, duty!.Seconds - player.DutyRemaining) : 0f;
        ServeProgress = open && player.IsServing && duty!.ServeSeconds > 0
            ? Math.Clamp(1f - (player.ServeRemaining / duty.ServeSeconds), 0f, 1f)
            : 0f;
    }

    private Vec2? SpotCentre(string? spotId)
    {
        if (spotId is null) return null;
        var spots = _config!.Level.HidingSpots;
        for (var i = 0; i < spots.Count; i++)
            if (spots[i].Id == spotId) return new GridPos(spots[i].X, spots[i].Y).Center;
        return null;
    }

    /// <summary>Looks a role up by id without LINQ (this runs every tick).</summary>
    private static RoleConfig? Find(RolesConfig? roles, string? id)
    {
        if (roles is null || string.IsNullOrEmpty(id)) return null;
        var list = roles.Roles;
        for (var i = 0; i < list.Count; i++)
            if (list[i].Id == id) return list[i];
        return null;
    }
}
