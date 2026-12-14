using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;

namespace Wdid.Presentation.Tests.Spike;

/// <summary>
/// G0 art spike: draws the level (floors by zone, walls, doors, furniture, props, hiding spots, items, the train) from a
/// real Core <see cref="World"/> with the Roguelike City and Indoor packs at 2× (one 16 px tile = one 32 px game tile).
/// Read-only and drawn once; sprite indices are the ones listed in docs/art-inventory.md. Gaps the packs do not fill
/// stay code-drawn here, as the inventory says.
/// </summary>
public sealed partial class SpikeMap : Node2D
{
    private const float T = Palette.Tile;

    private World _world = null!;
    private SpikeSheet _city = null!;
    private SpikeSheet _indoor = null!;
    private SpikeSheet _urban = null!;

    public void Bind(World world, SpikeSheet city, SpikeSheet indoor, SpikeSheet urban)
    {
        _world = world;
        _city = city;
        _indoor = indoor;
        _urban = urban;
    }

    public override void _Draw()
    {
        var map = _world.Map;
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
            DrawTile(map, new GridPos(x, y));
        DrawTrain();
        DrawSpots();
        DrawProps();
        DrawItems();
    }

    private static Rect2 Cell(GridPos p) => new(p.X * T, p.Y * T, T, T);

    private void DrawTile(WorldMap map, GridPos p)
    {
        var tile = map.TileAt(p);
        var cell = Cell(p);
        switch (tile.Kind)
        {
            case "wall":
                _city.Draw(this, IsIndoorWall(map, p) ? 186 : 190, cell);
                return;
            case "water":
                DrawWater(map, p, cell);
                return;
            case "hedge":
                _city.Draw(this, 888, cell);
                _city.Draw(this, 512, cell);
                return;
        }

        DrawFloor(map, p, tile.ZoneId, cell);
        switch (tile.Kind)
        {
            case "tree": _city.Draw(this, 438, cell); break;
            case "door": _city.Draw(this, tile.ZoneId switch { "station" => 800, "restroom" => 1019, _ => 982 }, cell); break;
            case "counter": _indoor.Draw(this, 325, cell); break;
            case "barrier": _city.Draw(this, 209, cell); break;
            case "gate": _city.Draw(this, 283, cell); break;
            case "kiosk": _city.Draw(this, 550, cell); break;
            case "furniture" when tile.ZoneId == "park":
                var left = map.TileAt(new GridPos(p.X - 1, p.Y)).Kind == "furniture";
                _city.Draw(this, left ? 573 : 572, cell);
                break;
            case "furniture": _indoor.Draw(this, 59, cell); break;
            case "cabinet": DrawCabinet(cell); break;
        }
    }

    private void DrawFloor(WorldMap map, GridPos p, string? zone, Rect2 cell)
    {
        var index = zone switch
        {
            "street" => 704,
            "service_alley" => 714,
            "cafe" => 169,
            "cafe_queue" => 706,
            "kitchen" => 709,
            "restroom" => 710,
            "park" => 888,
            "station" => 703,
            "station_gates" => 16,
            "platform" => map.TileAt(new GridPos(p.X, p.Y - 1)).ZoneId == "train" ? 751 : 13,
            "train" => 714,
            _ => 704,
        };
        _city.Draw(this, index, cell);
    }

    /// <summary>A wall that borders the café block is brick; everything else is grey stone.</summary>
    private static bool IsIndoorWall(WorldMap map, GridPos p)
    {
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (map.TileAt(new GridPos(p.X + dx, p.Y + dy)).ZoneId is "cafe" or "cafe_queue" or "kitchen" or "restroom") return true;
        }

        return false;
    }

    /// <summary>Pond 9-slice from the pack's water edges; the centre is the plain lower half of the top edge, twice.</summary>
    private void DrawWater(WorldMap map, GridPos p, Rect2 cell)
    {
        bool W(int dx, int dy) => map.TileAt(new GridPos(p.X + dx, p.Y + dy)).Kind == "water";
        var top = !W(0, -1);
        var bottom = !W(0, 1);
        var left = !W(-1, 0);
        var right = !W(1, 0);
        if (!top && !bottom && !left && !right)
        {
            var half = new Rect2(_city.Region(175).Position + new Vector2(0, 8), new Vector2(16, 8));
            DrawTextureRectRegion(_city.Texture, new Rect2(cell.Position, new Vector2(T, T / 2)), half);
            DrawTextureRectRegion(_city.Texture, new Rect2(cell.Position + new Vector2(0, T / 2), new Vector2(T, T / 2)), half);
            return;
        }

        var index = (top, bottom, left, right) switch
        {
            (true, _, true, _) => 174,
            (true, _, _, true) => 176,
            (true, _, _, _) => 175,
            (_, true, true, _) => 248,
            (_, true, _, true) => 250,
            (_, true, _, _) => 249,
            (_, _, true, _) => 211,
            _ => 213,
        };
        _city.Draw(this, index, cell);
    }

    private void DrawCabinet(Rect2 cell)
    {
        var state = _world.State.Props.Find(pr => pr.Id == "kitchen_cabinet");
        _indoor.Draw(this, 363, cell, state?.Unlocked == true ? new Color(0.7f, 0.7f, 0.7f) : null);
        if (state?.Unlocked != true) DrawRect(new Rect2(cell.GetCenter() + new Vector2(4, -2), new Vector2(4, 6)), new Color(0.95f, 0.8f, 0.3f));
    }

    private void DrawTrain()
    {
        var map = _world.Map;
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var p = new GridPos(x, y);
            if (map.TileAt(p).ZoneId != "train") continue;
            var cell = Cell(p);
            if (_world.State.Mission.TrainPresent)
            {
                // No train in the family: a carriage from concrete roof slabs with a band of the pack's glass.
                var lowerRow = map.TileAt(new GridPos(x, y + 1)).ZoneId != "train";
                _city.Draw(this, lowerRow && x % 3 != 0 ? 345 : 9, cell);
            }
            else
            {
                DrawLine(cell.Position + new Vector2(0, 10), cell.Position + new Vector2(T, 10), new Color(0.55f, 0.5f, 0.45f), 2);
                DrawLine(cell.Position + new Vector2(0, 22), cell.Position + new Vector2(T, 22), new Color(0.55f, 0.5f, 0.45f), 2);
            }
        }
    }

    private void DrawSpots()
    {
        foreach (var spot in _world.Config.Level.HidingSpots)
        {
            var cell = Cell(new GridPos(spot.X, spot.Y));
            switch (spot.Kind)
            {
                case "restroom": _indoor.Draw(this, 416, cell); break;
                case "phone_booth": _city.Draw(this, 282, cell, new Color(1f, 0.45f, 0.4f)); break;
                case "bush": _city.Draw(this, 512, cell); break;
                case "crowd":
                    // Waiting travellers as a hiding spot: three dimmed Urban walkers.
                    for (var i = 0; i < 3; i++)
                        _urban.Draw(this, (3 * (i + 1) * 27) + 24, new Rect2(cell.Position + new Vector2((i * 10) - 10, (i % 2 * 4) - 4), new Vector2(T, T)), new Color(0.75f, 0.75f, 0.8f));
                    break;
            }
        }
    }

    private void DrawProps()
    {
        var level = _world.Config.Level;
        foreach (var prop in level.Props)
        {
            var state = _world.State.Props.Find(s => s.Id == prop.Id);
            var cell = Cell(new GridPos(prop.X, prop.Y));
            var c = cell.GetCenter();
            switch (prop.Kind)
            {
                case "lamp" when state?.Bent == true:
                    DrawSetTransform(c, 0.9f, Vector2.One);
                    _city.Draw(this, 599, new Rect2(-T / 2, -T / 2, T, T));
                    DrawSetTransform(Vector2.Zero, 0, Vector2.One);
                    break;
                case "lamp":
                    _city.Draw(this, 599, cell);
                    break;
                case "clock":
                    // No clock in the family: code-drawn in the pack's greys.
                    DrawCircle(c, 9, new Color(0.93f, 0.93f, 0.9f));
                    DrawArc(c, 9, 0, Mathf.Tau, 20, new Color(0.35f, 0.37f, 0.4f), 2);
                    DrawLine(c, c + (state?.Bent == true ? new Vector2(7, 7) : new Vector2(0, -7)), new Color(0.2f, 0.2f, 0.22f), 2);
                    break;
            }
        }
    }

    private void DrawItems()
    {
        foreach (var item in _world.State.Items)
        {
            if (!item.OnGround) continue;
            var c = Palette.ToPixels(item.Position);
            switch (item.Id)
            {
                case "cake":
                    _indoor.Draw(this, 98, new Rect2(c - new Vector2(T / 2, T / 2), new Vector2(T, T)), new Color(1f, 0.75f, 0.85f));
                    break;
                default:
                    // Briefcase, key, newspaper: no sprite in the family (MISSING in the inventory), small code-drawn icons.
                    var color = item.Id switch { "briefcase" => new Color(0.35f, 0.2f, 0.1f), "kitchen_key" => new Color(0.95f, 0.8f, 0.3f), _ => new Color(0.92f, 0.92f, 0.88f) };
                    DrawRect(new Rect2(c - new Vector2(7, 5), new Vector2(14, 10)), color);
                    DrawRect(new Rect2(c - new Vector2(7, 5), new Vector2(14, 10)), new Color(0.1f, 0.1f, 0.12f), false, 2);
                    break;
            }
        }
    }
}
