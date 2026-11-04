using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;

namespace Wdid.Presentation;

/// <summary>Draws the static tile grid once (floors by zone, walls, furniture, water…).</summary>
public partial class TileLayer : Node2D
{
    private WorldMap? _map;

    public void Bind(WorldMap map)
    {
        _map = map;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_map is null) return;
        var t = Palette.Tile;
        for (var y = 0; y < _map.Height; y++)
        for (var x = 0; x < _map.Width; x++)
        {
            var tile = _map.TileAt(new GridPos(x, y));
            var rect = new Rect2(x * t, y * t, t, t);
            DrawRect(rect, Palette.Zone(tile.ZoneId));
            switch (tile.Kind)
            {
                case "wall": DrawRect(rect, Palette.Wall); break;
                case "hedge": DrawRect(rect, Palette.Hedge); break;
                case "tree":
                    DrawCircle(rect.GetCenter(), t * 0.45f, Palette.Tree);
                    break;
                case "water": DrawRect(rect, Palette.Water); break;
                case "furniture": DrawRect(rect.Grow(-3), Palette.Furniture); break;
                case "counter": DrawRect(rect.Grow(-1), Palette.Counter); break;
                case "barrier":
                    DrawRect(rect.Grow(-6), Palette.Barrier);
                    DrawLine(rect.Position + new Vector2(4, 6), rect.End - new Vector2(4, 6), Palette.Wall, 2);
                    break;
                case "gate": DrawRect(rect.Grow(-4), Palette.Gate, false, 2); break;
                case "kiosk": DrawRect(rect.Grow(-1), Palette.Kiosk); break;
                case "cabinet": DrawRect(rect.Grow(-2), Palette.Counter); break;
                case "door": DrawRect(rect.Grow(-2), Palette.Door, false, 2); break;
            }

            if (tile.Kind == "floor" || tile.Kind == "door")
                DrawRect(rect, new Color(0, 0, 0, 0.06f), false, 1);
        }
    }
}
