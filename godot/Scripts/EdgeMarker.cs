using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// A small arrow at the screen edge towards what matters and is off screen: the nearest tile where the current mission
/// step can be done, so nobody waits in the wrong place without knowing, and a hiding place that was just pointed out.
/// It slides along the edge past the HUD's panels. The goal's tiles are asked for once per step; drawing allocates nothing.
/// </summary>
public partial class EdgeMarker : Control
{
    private const float Inset = 30f;
    private const float Radius = 13f;
    private World _world = null!;
    private AwarenessView _awareness = null!;
    private Control[] _panels = Array.Empty<Control>();
    private IReadOnlyList<GridPos> _goal = Array.Empty<GridPos>();
    private int _goalKey = int.MinValue;

    /// <summary>Whether the last frame pointed at the goal (read by the smoke test).</summary>
    public bool ShowsGoal { get; private set; }

    /// <param name="panels">What the arrow must not lie on; listed from the screen corner inwards where they stack.</param>
    public void Bind(World world, AwarenessView awareness, params Control[] panels)
    {
        (_world, _awareness, _panels) = (world, awareness, panels);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        ShowsGoal = false;
        for (var i = 0; i < _awareness.SpotsMarked; i++) Point(_awareness.MarkedSpot(i), Palette.Refuge);
        var mission = _world.State.Mission;
        if (mission.Completed) return;
        var key = mission.StepIndex + (_world.State.Layer.Number * 1000);
        if (key != _goalKey)
        {
            _goalKey = key;
            _goal = _world.GoalTiles();
        }

        var player = _world.State.Player.Position;
        var best = -1;
        var nearest = float.MaxValue;
        for (var i = 0; i < _goal.Count; i++)
        {
            var distance = Vec2.Distance(_goal[i].Center, player);
            if (distance >= nearest) continue;
            (best, nearest) = (i, distance);
        }

        if (best >= 0) ShowsGoal = Point(Palette.ToPixels(_goal[best].Center), Palette.Goal);
    }

    /// <summary>Draws the arrow unless the place is on screen; returns whether it did.</summary>
    private bool Point(Vector2 place, Color color)
    {
        var target = GetViewport().GetCanvasTransform() * place;
        var view = GetViewportRect().Size;
        var at = target.Clamp(Vector2.One * Inset, view - (Vector2.One * Inset));
        if (at == target) return false; // on screen, and not just by its rim
        foreach (var panel in _panels)
        {
            var taken = panel.GetRect().Grow(Radius + 4f);
            if (panel.Visible && taken.HasPoint(at)) at.Y = at.Y < view.Y / 2 ? taken.End.Y : taken.Position.Y;
        }

        var ahead = (target - at).Normalized();
        var side = new Vector2(-ahead.Y, ahead.X);
        var tip = at + (ahead * 7f);
        DrawCircle(at, Radius, new Color(0, 0, 0, 0.7f));
        DrawArc(at, Radius, 0, Mathf.Tau, 24, color, 2f);
        DrawLine(tip, tip - (ahead * 8f) + (side * 6f), color, 3f);
        DrawLine(tip, tip - (ahead * 8f) - (side * 6f), color, 3f);
        return true;
    }
}
