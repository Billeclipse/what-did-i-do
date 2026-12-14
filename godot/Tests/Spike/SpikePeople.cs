using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;

namespace Wdid.Presentation.Tests.Spike;

/// <summary>
/// G0 art spike: draws the Projections or the player as character sprites, at the positions the real
/// <see cref="ActorsView"/> reports, in one of two candidate sets: the RPG Urban Pack's six walkers (four directions) or
/// the Roguelike Characters pack's layered front-facing people. Real staff and the player in a role keep the R3
/// code-drawn uniform on top (<see cref="UniformPainter"/>). Mood is not shown by the body any more; the awareness
/// views draw it.
/// </summary>
public sealed partial class SpikePeople : Node2D
{
    /// <summary>Roguelike Characters layers: body (skin), legs, shirt, hair — indices into the 54-column sheet.</summary>
    private static readonly int[][] RoguelikeLooks =
    {
        new[] { 0, 3, 6, 19 }, new[] { 54, 4, 276, 236 }, new[] { 108, 57, 284, 293 }, new[] { 0, 3, 10, 74 },
        new[] { 54, 3, 280, 20 }, new[] { 0, 4, 222, 347 }, new[] { 108, 3, 15, 128 }, new[] { 54, 57, 170, 239 },
    };

    /// <summary>From the feet (the sim position) to the middle of the sprite's body, where the R3 uniform shapes go.</summary>
    private static readonly Vector2 Body = new(0, -6);

    private readonly UniformPainter _uniforms = new();
    private World _world = null!;
    private ActorsView _actors = null!;
    private RoleReadout _roles = null!;
    private SpikeSheet _urban = null!;
    private SpikeSheet _chars = null!;
    private bool _player;
    private bool _roguelike;

    public void Bind(World world, ActorsView actors, RoleReadout roles, SpikeSheet urban, SpikeSheet chars, bool player, bool roguelike)
    {
        _world = world;
        _actors = actors;
        _roles = roles;
        _urban = urban;
        _chars = chars;
        _player = player;
        _roguelike = roguelike;
    }

    public override void _Draw()
    {
        if (_player)
        {
            DrawPlayer();
            return;
        }

        var npcs = _world.State.Npcs;
        for (var i = 0; i < npcs.Count; i++)
        {
            var npc = npcs[i];
            var pos = _actors.PixelPosition(npc.Id, npc.Position);
            var look = (int)(StableHash(npc.Id) % 1000);
            DrawPerson(pos, npc.Facing, look, null);
            if (_roles.StaffRoleOf(i) is { } staff) _uniforms.Draw(this, staff.Id, pos + Body, Facing(npc.Facing), 10f);
        }
    }

    private void DrawPlayer()
    {
        var p = _world.State.Player;
        var pos = _actors.PixelPosition(ActorIds.Player, p.Position);
        var alpha = p.Hidden ? 0.35f : 1f;
        // Soft outline: the sprite in white, one art pixel out in the four directions, then the sprite.
        foreach (var o in new[] { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, -2), new Vector2(0, 2) })
            DrawPerson(pos + o, p.Facing, 1, new Color(1, 1, 1, 0.9f * alpha), silhouette: true);
        DrawPerson(pos, p.Facing, 1, new Color(1, 1, 1, alpha));
        if (_roles.Role is { } role) _uniforms.Draw(this, role.Id, pos + Body, Facing(p.Facing), 9f, alpha);
    }

    private void DrawPerson(Vector2 feet, Vec2 facing, int look, Color? modulate, bool silhouette = false)
    {
        var dest = new Rect2(feet - new Vector2(Palette.Tile / 2, Palette.Tile * 0.7f), new Vector2(Palette.Tile, Palette.Tile));
        var mod = silhouette ? new Color(10, 10, 10, modulate!.Value.A) : modulate;
        if (_roguelike)
        {
            foreach (var layer in RoguelikeLooks[look % RoguelikeLooks.Length])
                _chars.Draw(this, layer, dest, mod, facing.X > 0.3f);
            return;
        }

        // Urban walker k: rows 3k..3k+2 (idle, two walk frames), columns 23 side / 24 down / 25 up.
        var column = Math.Abs(facing.Y) >= Math.Abs(facing.X) ? (facing.Y > 0 ? 24 : 25) : 23;
        var walker = look % 6;
        _urban.Draw(this, (3 * walker * 27) + column, dest, mod, column == 23 && facing.X > 0);
    }

    private static Vector2 Facing(Vec2 f) => new Vector2(f.X, f.Y).Normalized();

    /// <summary>FNV-1a: the same Projection always gets the same look (string.GetHashCode is randomised per process).</summary>
    private static uint StableHash(string s)
    {
        var h = 2166136261u;
        foreach (var ch in s) h = (h ^ ch) * 16777619u;
        return h;
    }
}
