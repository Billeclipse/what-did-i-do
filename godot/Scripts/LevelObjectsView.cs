using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Draws dynamic level objects with the CC0 packs (<see cref="SpriteCatalog"/>): hiding spots, items on the ground,
/// props (bent or not, the cabinet locked or open), the train or its empty track. Zone names are
/// left to G4's signs (G3 removed the floor labels and the counter's "ORDER", which the dusk half-hid).
/// Static lookups (train area, prop state indices) are computed once; a frame allocates nothing.
/// </summary>
public partial class LevelObjectsView : Node2D
{
    private const float T = Palette.Tile;
    private static readonly Color CupboardInside = new(0.2f, 0.14f, 0.1f);
    private static readonly Color CupboardDoor = new(0.8f, 0.62f, 0.45f);

    private const float ShudderSeconds = 0.8f;
    private static readonly Color ShudderColor = new(0.85f, 0.55f, 1f);

    private World? _world;
    private SpriteCatalog? _art;
    private Rect2? _trainRect;
    private int[] _propStateIndex = Array.Empty<int>();
    private string? _shuddering;
    private long _shudderTick = -1;

    /// <summary>A prop that resisted a Bend shakes for a moment inside a violet ring.</summary>
    public void Shudder(string propId)
    {
        _shuddering = propId;
        _shudderTick = _world!.State.Tick;
    }

    public void Bind(World world, SpriteCatalog art)
    {
        _world = world;
        _art = art;
        _trainRect = FindTrainRect(world);
        var props = world.Config.Level.Props;
        _propStateIndex = new int[props.Count];
        for (var i = 0; i < props.Count; i++) _propStateIndex[i] = world.State.Props.FindIndex(p => p.Id == props[i].Id);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null || _art is null) return;
        var level = _world.Config.Level;

        if (_trainRect is { } train)
        {
            if (_world.State.Mission.TrainPresent) TrainPainter.DrawTrain(this, train);
            else TrainPainter.DrawTrack(this, train);
        }

        for (var s = 0; s < level.HidingSpots.Count; s++)
        {
            var spot = level.HidingSpots[s];
            DrawSpot(_art, spot.Kind, Cell(spot.X, spot.Y));
        }

        for (var i = 0; i < level.Props.Count; i++)
        {
            var prop = level.Props[i];
            var cell = Cell(prop.X, prop.Y);
            if (prop.Id == _shuddering && AwarenessView.Phase(_world, _shudderTick, 1f, ShudderSeconds) is var p and < 1f)
            {
                DrawArc(cell.GetCenter(), 18f + (22f * p), 0, Mathf.Tau, 32, new Color(ShudderColor, 1f - p), 4f);
                cell.Position += new Vector2(MathF.Sin(p * 60f) * 4f * (1f - p), 0);
            }

            DrawProp(_art, prop.Kind, _world.State.Props[_propStateIndex[i]], cell);
        }

        foreach (var item in _world.State.Items)
        {
            if (item.OnGround) DrawItem(_art, item.Id, Palette.ToPixels(item.Position));
        }
    }

    private static Rect2 Cell(int x, int y) => new(x * T, y * T, T, T);

    private void DrawSpot(SpriteCatalog art, string kind, Rect2 cell)
    {
        switch (kind)
        {
            case "bush": art.City.Draw(this, SpriteCatalog.Bush, cell); break;
            case "phone_booth": art.City.Draw(this, SpriteCatalog.PhoneBooth, cell, new Color(1f, 0.45f, 0.4f)); break;
            case "restroom": art.Indoor.Draw(this, SpriteCatalog.Toilet, cell); break;
            case "kiosk": break; // the kiosk tile itself is the spot
            case "crowd":
                // Waiting travellers: three dimmed walkers (bodies 1–3), staggered.
                for (var i = 0; i < 3; i++)
                {
                    var dest = new Rect2(cell.Position + new Vector2((i * 10) - 10, (i % 2 * 4) - 4), new Vector2(T, T));
                    art.Urban.Draw(this, SpriteCatalog.WalkerDown(i + 1), dest, new Color(0.75f, 0.75f, 0.8f));
                }

                break;
            default:
                DrawRect(cell.Grow(-8), new Color(0.3f, 0.2f, 0.35f, 0.6f), false, 2);
                break;
        }
    }

    private void DrawProp(SpriteCatalog art, string kind, PropState state, Rect2 cell)
    {
        var c = cell.GetCenter();
        switch (kind)
        {
            case "lamp" when state.Bent:
                DrawSetTransform(c, 0.9f, Vector2.One);
                art.City.Draw(this, SpriteCatalog.Lamp, new Rect2(-T / 2, -T / 2, T, T));
                DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                break;
            case "lamp":
                art.City.Draw(this, SpriteCatalog.Lamp, cell);
                break;
            case "clock":
                // No clock in the packs: a face in their greys; bent = hands askew.
                DrawCircle(c, 9, state.Bent ? new Color(0.9f, 0.7f, 0.9f) : SpriteCatalog.ClockFace);
                DrawArc(c, 9, 0, Mathf.Tau, 20, SpriteCatalog.ClockRim, 2);
                DrawLine(c, c + (state.Bent ? new Vector2(7, 7) : new Vector2(0, -7)), SpriteCatalog.Ink, 2);
                DrawLine(c, c + (state.Bent ? new Vector2(-6, 2) : new Vector2(5, 0)), SpriteCatalog.Ink, 2);
                break;
            case "cabinet":
                DrawCabinet(art, cell, state.Unlocked);
                break;
            case "bench" when state.Bent:
                DrawLine(c - new Vector2(16, 0), c + new Vector2(16, -10), new Color(0.9f, 0.6f, 0.9f), 3);
                break;
        }
    }

    /// <summary>Locked: the cupboard with a brass padlock. Unlocked: its door swung open on a dark, empty inside.</summary>
    private void DrawCabinet(SpriteCatalog art, Rect2 cell, bool unlocked)
    {
        art.Indoor.Draw(this, SpriteCatalog.Cupboard, cell);
        var p = cell.Position;
        if (unlocked)
        {
            DrawRect(new Rect2(p + new Vector2(9, 5), new Vector2(14, 24)), CupboardInside);
            DrawRect(new Rect2(p + new Vector2(9, 16), new Vector2(14, 2)), CupboardDoor.Darkened(0.4f));
            var door = new Rect2(p + new Vector2(24, 3), new Vector2(7, 28));
            DrawRect(door, CupboardDoor);
            DrawRect(door, SpriteCatalog.Ink, false, 1.5f);
            return;
        }

        var lockAt = p + new Vector2(16, 17);
        DrawArc(lockAt, 3.5f, Mathf.Pi, Mathf.Tau, 8, SpriteCatalog.Ink, 2);
        DrawRect(new Rect2(lockAt + new Vector2(-5, 0), new Vector2(10, 8)), SpriteCatalog.Brass);
        DrawRect(new Rect2(lockAt + new Vector2(-5, 0), new Vector2(10, 8)), SpriteCatalog.Ink, false, 1.5f);
        DrawRect(new Rect2(lockAt + new Vector2(-1, 2), new Vector2(2, 4)), SpriteCatalog.Ink);
    }

    private void DrawItem(SpriteCatalog art, string id, Vector2 c)
    {
        if (id == "cake")
        {
            art.Indoor.Draw(this, SpriteCatalog.Bun, new Rect2(c - new Vector2(T / 2, T / 2), new Vector2(T, T)), new Color(1f, 0.75f, 0.85f));
            return;
        }

        // Briefcase, key, newspaper: no sprite in the packs, small icons in their colours.
        var color = id switch { "briefcase" => new Color(0.35f, 0.2f, 0.1f), "kitchen_key" => SpriteCatalog.Brass, _ => new Color(0.92f, 0.92f, 0.88f) };
        var box = new Rect2(c - new Vector2(7, 5), new Vector2(14, 10));
        DrawRect(box, color);
        DrawRect(box, SpriteCatalog.Ink, false, 2);
    }

    private static Rect2? FindTrainRect(World world)
    {
        var t = Palette.Tile;
        var minX = int.MaxValue; var maxX = -1; var minY = int.MaxValue; var maxY = -1;
        for (var y = 0; y < world.Map.Height; y++)
        for (var x = 0; x < world.Map.Width; x++)
        {
            if (world.Map.TileAt(new GridPos(x, y)).ZoneId != "train") continue;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }

        return maxX < 0 ? null : new Rect2(minX * t, minY * t, (maxX - minX + 1) * t, (maxY - minY + 1) * t);
    }
}
