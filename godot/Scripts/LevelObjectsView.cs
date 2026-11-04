using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Draws dynamic level objects: hiding spots, items on the ground, props (bent or not), the train and labels.
/// Static lookups (train area, prop state indices, label list) are computed once; a frame allocates nothing.
/// </summary>
public partial class LevelObjectsView : Node2D
{
    private static readonly (string Text, float X, float Y)[] ZoneLabels =
    {
        ("THE CAFÉ", 6f, 12.6f), ("KITCHEN", 14.3f, 5.7f), ("STATION", 40.5f, 12.6f), ("PARK", 2.0f, 32.6f),
    };

    private World? _world;
    private Font? _font;
    private Rect2? _trainRect;
    private int[] _propStateIndex = Array.Empty<int>();

    public void Bind(World world)
    {
        _world = world;
        _font = ThemeDB.FallbackFont;
        _trainRect = FindTrainRect(world);
        var props = world.Config.Level.Props;
        _propStateIndex = new int[props.Count];
        for (var i = 0; i < props.Count; i++) _propStateIndex[i] = world.State.Props.FindIndex(p => p.Id == props[i].Id);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null) return;
        var font = _font;
        var level = _world.Config.Level;

        DrawTrain();

        for (var s = 0; s < level.HidingSpots.Count; s++)
        {
            var spot = level.HidingSpots[s];
            var c = Palette.ToPixels(new GridPos(spot.X, spot.Y).Center);
            switch (spot.Kind)
            {
                case "bush":
                    DrawCircle(c + new Vector2(-6, 3), 11, new Color(0.15f, 0.45f, 0.18f));
                    DrawCircle(c + new Vector2(6, 2), 12, new Color(0.18f, 0.5f, 0.2f));
                    DrawCircle(c + new Vector2(0, -6), 11, new Color(0.2f, 0.55f, 0.22f));
                    break;
                case "phone_booth":
                    DrawRect(new Rect2(c - new Vector2(10, 14), new Vector2(20, 28)), new Color(0.75f, 0.12f, 0.12f));
                    DrawRect(new Rect2(c - new Vector2(6, 9), new Vector2(12, 12)), new Color(0.7f, 0.85f, 0.95f, 0.8f));
                    break;
                case "restroom":
                    DrawString(font, c + new Vector2(-12, 5), "WC", HorizontalAlignment.Left, -1, 14, new Color(0.15f, 0.2f, 0.3f));
                    break;
                case "crowd":
                    for (var i = 0; i < 5; i++)
                        DrawCircle(c + new Vector2((i % 3 * 9) - 9, (i / 3 * 9) - 4), 5, new Color(0.65f, 0.65f, 0.7f));
                    break;
                default:
                    DrawRect(new Rect2(c - new Vector2(8, 8), new Vector2(16, 16)), new Color(0.3f, 0.2f, 0.35f, 0.6f), false, 2);
                    break;
            }
        }

        for (var i = 0; i < level.Props.Count; i++)
        {
            var prop = level.Props[i];
            var state = _world.State.Props[_propStateIndex[i]];
            var c = Palette.ToPixels(new GridPos(prop.X, prop.Y).Center);
            switch (prop.Kind)
            {
                case "lamp":
                    var top = state.Bent ? c + new Vector2(14, -10) : c + new Vector2(0, -22);
                    DrawLine(c + new Vector2(0, 10), c + new Vector2(0, -6), new Color(0.2f, 0.2f, 0.22f), 3);
                    DrawLine(c + new Vector2(0, -6), top, new Color(0.2f, 0.2f, 0.22f), 3);
                    DrawCircle(top, 5, new Color(1f, 0.9f, 0.5f));
                    break;
                case "clock":
                    DrawCircle(c, 10, state.Bent ? new Color(0.9f, 0.7f, 0.9f) : Colors.White);
                    DrawLine(c, c + (state.Bent ? new Vector2(9, 9) : new Vector2(0, -8)), Colors.Black, 2);
                    break;
                case "counter":
                    DrawString(font, c + new Vector2(-24, 5), "ORDER", HorizontalAlignment.Left, -1, 11, Colors.White);
                    break;
                case "cabinet":
                    var doorColor = state.Unlocked ? new Color(0.3f, 0.22f, 0.15f) : new Color(0.55f, 0.4f, 0.25f);
                    DrawRect(new Rect2(c - new Vector2(12, 12), new Vector2(24, 24)), doorColor);
                    DrawRect(new Rect2(c - new Vector2(12, 12), new Vector2(24, 24)), Colors.Black, false, 1.5f);
                    if (!state.Unlocked) DrawCircle(c + new Vector2(6, 0), 2.5f, new Color(0.95f, 0.8f, 0.3f));
                    break;
                case "bench" when state.Bent:
                    DrawLine(c - new Vector2(16, 0), c + new Vector2(16, -10), new Color(0.9f, 0.6f, 0.9f), 3);
                    break;
            }
        }

        foreach (var item in _world.State.Items)
        {
            if (!item.OnGround) continue;
            var c = Palette.ToPixels(item.Position);
            var color = item.Id switch
            {
                "briefcase" => new Color(0.35f, 0.2f, 0.1f), "cake" => new Color(1f, 0.6f, 0.75f), "kitchen_key" => new Color(0.95f, 0.8f, 0.3f),
                _ => Colors.White,
            };
            DrawRect(new Rect2(c - new Vector2(7, 5), new Vector2(14, 10)), color);
            DrawRect(new Rect2(c - new Vector2(7, 5), new Vector2(14, 10)), Colors.Black, false, 1);
        }

        foreach (var (text, x, y) in ZoneLabels)
            DrawString(font, new Vector2(x * Palette.Tile, y * Palette.Tile), text, HorizontalAlignment.Left, -1, 12, new Color(1, 1, 1, 0.55f));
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

    private void DrawTrain()
    {
        if (_trainRect is not { } rect) return;
        if (_world!.State.Mission.TrainPresent)
        {
            DrawRect(rect.Grow(-2), new Color(0.25f, 0.35f, 0.6f, 0.55f));
            for (var x = rect.Position.X + 20; x < rect.End.X - 20; x += 48)
                DrawRect(new Rect2(x, rect.Position.Y + 6, 28, 12), new Color(0.8f, 0.9f, 1f, 0.5f));
        }
        else
        {
            for (var y = rect.Position.Y + 10; y < rect.End.Y; y += 24)
                DrawLine(new Vector2(rect.Position.X, y), new Vector2(rect.End.X, y), new Color(0.5f, 0.45f, 0.4f), 2);
        }
    }
}
