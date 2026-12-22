using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation.Tests.Spike;

/// <summary>
/// G0 art spike: the Projections' vision cones from the sim's own polygons (<see cref="VisionConeBuilder"/>, as
/// <see cref="ActorsView"/> builds them) — never Godot light occlusion. Option A ("dusk") draws them as additive warm light
/// on a dimmed map; option B ("daylight") as today's translucent mood-coloured overlay. With <see cref="Dim"/> set it
/// only darkens everything drawn before it (multiply), which is the dusk itself.
/// </summary>
public sealed partial class SpikeCones : Node2D
{
    private readonly List<Vec2> _rim = new();
    private World _world = null!;
    private bool _light;

    /// <summary>Set for the dusk layer: a full-map multiply rectangle instead of cones.</summary>
    public Color? Dim { get; set; }

    /// <summary>Set for the dusk layer: an additive glow around the player instead of cones.</summary>
    public bool Glow { get; set; }

    public void Bind(World world, bool light)
    {
        _world = world;
        _light = light;
        if (light || Dim is not null || Glow) Material = new CanvasItemMaterial { BlendMode = Dim is not null ? CanvasItemMaterial.BlendModeEnum.Mul : CanvasItemMaterial.BlendModeEnum.Add };
    }

    public override void _Draw()
    {
        if (Dim is { } dim)
        {
            DrawRect(new Rect2(-4000, -4000, 12000, 12000), dim);
            return;
        }

        if (Glow)
        {
            // The player's soft personal light: stacked additive discs, brightest at the centre.
            var at = Palette.ToPixels(_world.State.Player.Position);
            for (var r = 56; r >= 8; r -= 8) DrawCircle(at, r, new Color(0.07f, 0.065f, 0.055f));
            return;
        }

        var builder = new VisionConeBuilder(_world.Map, _world.Context.Sight);
        foreach (var npc in _world.State.Npcs)
        {
            builder.Build(npc.EyePosition, npc.EyeFacing, npc.EyeRange, npc.EyeHalfAngle, _rim);
            if (_rim.Count < 2) continue;
            // A fan from the eye, like ActorsView: the visibility polygon is star-shaped around the eye, not convex.
            var color = ConeColor(npc);
            var colors = new[] { color, color, color };
            var eye = Palette.ToPixels(npc.EyePosition);
            for (var i = 1; i < _rim.Count; i++)
                DrawPrimitive(new[] { eye, Palette.ToPixels(_rim[i - 1]), Palette.ToPixels(_rim[i]) }, colors, Array.Empty<Vector2>());
        }
    }

    private Color ConeColor(NpcState npc)
    {
        if (!_light)
        {
            var opacity = npc.Mood != NpcMood.Friendly ? 0.14f : npc.SeesPlayer ? 0.07f : 0.07f * ActorsView.IdleConeOpacity;
            return new Color(Palette.Mood(npc.Mood), opacity);
        }

        // Light: warm lamplight for a calm gaze, the mood's colour once it means trouble; brighter when it sees the player.
        var tint = npc.Mood == NpcMood.Friendly ? new Color(1f, 0.82f, 0.55f) : Palette.Mood(npc.Mood);
        var strength = npc.Mood != NpcMood.Friendly ? 0.32f : npc.SeesPlayer ? 0.24f : 0.13f;
        return new Color(tint.R * strength, tint.G * strength, tint.B * strength);
    }
}
