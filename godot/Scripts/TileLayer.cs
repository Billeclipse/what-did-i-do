using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;

namespace Wdid.Presentation;

/// <summary>
/// Draws the static tile grid once with the CC0 packs (art at 2×: one 16 px sprite fills one 32 px tile): floors by
/// zone, walls as roofs with a front façade only on their south face (so thick walls never read striped), doors,
/// water, hedges, trees and furniture. Things that change (cabinet, train, props) are <see cref="LevelObjectsView"/>'s.
/// </summary>
public partial class TileLayer : Node2D
{
    private const float T = Palette.Tile;
    private static readonly Color DoorWood = new(0.6f, 0.42f, 0.28f);

    private WorldMap? _map;
    private SpriteCatalog? _art;
    private byte[] _decor = Array.Empty<byte>();

    public void Bind(WorldMap map, SpriteCatalog art)
    {
        _map = map;
        _art = art;
        _decor = ParkDecor.Plan(map);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_map is null || _art is null) return;
        for (var y = 0; y < _map.Height; y++)
        for (var x = 0; x < _map.Width; x++)
            DrawTile(_map, _art, new GridPos(x, y));
    }

    private static Rect2 Cell(GridPos p) => new(p.X * T, p.Y * T, T, T);

    private static bool IsWall(WorldMap map, int x, int y) => map.TileAt(new GridPos(x, y)).Kind is "wall" or "void";

    private void DrawTile(WorldMap map, SpriteCatalog art, GridPos p)
    {
        var tile = map.TileAt(p);
        var cell = Cell(p);
        var decor = _decor[(p.Y * map.Width) + p.X];
        switch (tile.Kind)
        {
            case "wall" when decor == ParkDecor.BorderTree:
                art.City.Draw(this, SpriteCatalog.Grass, cell);
                art.City.Draw(this, (p.X + p.Y) % 2 == 0 ? SpriteCatalog.Tree : SpriteCatalog.TreeDark, cell);
                return;
            case "wall":
                DrawWall(map, art, p, cell);
                return;
            case "door" when !(IsWall(map, p.X, p.Y - 1) && IsWall(map, p.X, p.Y + 1)):
                art.City.Draw(this, Facade(map, p), cell);
                art.City.Draw(this, SpriteCatalog.Door(tile.ZoneId), cell);
                return;
            case "water":
                DrawWater(map, art, p, cell);
                return;
            case "hedge":
                art.City.Draw(this, SpriteCatalog.Grass, cell);
                art.City.Draw(this, SpriteCatalog.Bush, cell);
                return;
        }

        if (decor == ParkDecor.Path) art.City.Draw(this, SpriteCatalog.GravelPath, cell);
        else if (decor == ParkDecor.Bed) DrawFlowerBed(art, p, cell);
        else art.City.Draw(this, SpriteCatalog.Floor(tile.ZoneId), cell);
        if (tile.ZoneId == "platform" && map.TileAt(new GridPos(p.X, p.Y - 1)).ZoneId == "train")
            DrawRect(new Rect2(cell.Position + new Vector2(0, 4), new Vector2(T, 3)), SpriteCatalog.SafetyLine); // platform edge
        switch (tile.Kind)
        {
            case "door": DrawSideDoor(cell); break;
            case "tree": art.City.Draw(this, SpriteCatalog.Tree, cell); break;
            case "counter": DrawCounter(map, art, p, cell); break;
            case "barrier": art.City.Draw(this, SpriteCatalog.Barrier, cell); break;
            case "gate": art.City.Draw(this, SpriteCatalog.Gate, cell); break;
            case "kiosk": art.City.Draw(this, SpriteCatalog.Kiosk, cell); break;
            case "furniture" when tile.ZoneId == "park":
                var left = map.TileAt(new GridPos(p.X - 1, p.Y)).Kind == "furniture";
                art.City.Draw(this, left ? SpriteCatalog.BenchRight : SpriteCatalog.BenchLeft, cell);
                break;
            case "furniture": art.Indoor.Draw(this, SpriteCatalog.Table, cell); break;
        }
    }

    /// <summary>
    /// A wall with open ground to its south shows its front (brick or stone façade, kitchen fittings above the kitchen);
    /// any other wall tile is roof, with a light rim where it meets open ground and a shadow line above a façade.
    /// </summary>
    private void DrawWall(WorldMap map, SpriteCatalog art, GridPos p, Rect2 cell)
    {
        if (!IsWall(map, p.X, p.Y + 1))
        {
            art.City.Draw(this, ShopFront(map, p.X, p.Y) ? ShopPiece(map, p) : Facade(map, p), cell);
            if (map.TileAt(new GridPos(p.X, p.Y + 1)).ZoneId == "kitchen")
                art.Indoor.Draw(this, SpriteCatalog.KitchenFitting(p.X), cell);
            return;
        }

        var w = IsRoof(map, p.X - 1, p.Y);
        var e = IsRoof(map, p.X + 1, p.Y);
        var n = IsRoof(map, p.X, p.Y - 1);
        var s = IsRoof(map, p.X, p.Y + 1);
        if (!IsIndoor(map, p) && (w || e) && (n || s))
        {
            art.City.Draw(this, RoofPiece(n, s, w, e, p), cell);
            return;
        }

        DrawRect(cell, IsIndoor(map, p) ? SpriteCatalog.RoofRed : SpriteCatalog.RoofGrey);
        const float rim = 2f;
        if (!IsWall(map, p.X, p.Y - 1)) DrawRect(new Rect2(cell.Position, new Vector2(T, rim)), SpriteCatalog.RoofRim);
        if (!IsWall(map, p.X - 1, p.Y)) DrawRect(new Rect2(cell.Position, new Vector2(rim, T)), SpriteCatalog.RoofRim);
        if (!IsWall(map, p.X + 1, p.Y)) DrawRect(new Rect2(cell.End.X - rim, cell.Position.Y, rim, T), SpriteCatalog.RoofRim);
        if (!IsWall(map, p.X, p.Y + 2)) DrawRect(new Rect2(cell.Position.X, cell.End.Y - (2 * rim), T, 2 * rim), SpriteCatalog.RoofShade);
    }

    /// <summary>A roof tile: a wall with wall below it (so not a façade), inside the map.</summary>
    private static bool IsRoof(WorldMap map, int x, int y) => map.TileAt(new GridPos(x, y)).Kind == "wall" && IsWall(map, x, y + 1);

    /// <summary>
    /// A building at least two tiles deep and wide gets the City sheet's framed flat roof, rimmed on its open sides, with
    /// vents and hatches scattered by position (thin walls keep the plain code roof: the frame would stripe them).
    /// </summary>
    private static int RoofPiece(bool n, bool s, bool w, bool e, GridPos p) => (n, s, w, e) switch
    {
        (false, _, false, _) => SpriteCatalog.RoofTopLeft,
        (false, _, _, false) => SpriteCatalog.RoofTopRight,
        (false, _, _, _) => SpriteCatalog.RoofTop,
        (_, false, false, _) => SpriteCatalog.RoofBottomLeft,
        (_, false, _, false) => SpriteCatalog.RoofBottomRight,
        (_, false, _, _) => SpriteCatalog.RoofBottom,
        (_, _, false, _) => SpriteCatalog.RoofLeft,
        (_, _, _, false) => SpriteCatalog.RoofRight,
        _ => (((p.X * 7) + (p.Y * 13)) % 9) switch { 0 => SpriteCatalog.RoofVent, 4 => SpriteCatalog.RoofHatch, _ => SpriteCatalog.RoofCentre },
    };

    /// <summary>The street face of a stone building with roof behind it is a shop front, not a blank wall.</summary>
    private static bool ShopFront(WorldMap map, int x, int y) =>
        map.TileAt(new GridPos(x, y)).Kind == "wall" && !IsWall(map, x, y + 1) && IsRoof(map, x, y - 1)
        && map.TileAt(new GridPos(x, y + 1)).ZoneId == "street" && !IsIndoor(map, new GridPos(x, y));

    private static int ShopPiece(WorldMap map, GridPos p) =>
        !ShopFront(map, p.X - 1, p.Y) ? SpriteCatalog.ShopLeft : !ShopFront(map, p.X + 1, p.Y) ? SpriteCatalog.ShopRight : SpriteCatalog.ShopMiddle;

    private static int Facade(WorldMap map, GridPos p) => IsIndoor(map, p) ? SpriteCatalog.BrickFacade : SpriteCatalog.StoneFacade;

    /// <summary>A wall that borders the café block is brick (red roof); everything else is grey stone.</summary>
    private static bool IsIndoor(WorldMap map, GridPos p)
    {
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (map.TileAt(new GridPos(p.X + dx, p.Y + dy)).ZoneId is "cafe" or "cafe_queue" or "kitchen" or "restroom") return true;
        }

        return false;
    }

    /// <summary>A flower bed: bare earth with leaves and blooms in three colours, placed by position.</summary>
    private void DrawFlowerBed(SpriteCatalog art, GridPos p, Rect2 cell)
    {
        art.City.Draw(this, SpriteCatalog.Earth, cell);
        for (var i = 0; i < 8; i++)
        {
            var h = ParkDecor.Hash(p.X + (i * 31), p.Y + (i * 17));
            var at = cell.Position + new Vector2(4 + (h % 6 * 4), 4 + (h / 6 % 6 * 4));
            DrawRect(new Rect2(at + new Vector2(0, 2), new Vector2(4, 2)), SpriteCatalog.Leaf);
            var bloom = (h / 36 % 3) switch { 0 => SpriteCatalog.FlowerPink, 1 => SpriteCatalog.FlowerYellow, _ => SpriteCatalog.FlowerWhite };
            DrawRect(new Rect2(at, new Vector2(4, 2)), bloom);
        }
    }

    /// <summary>A door in a north–south wall (walls above and below; no front view exists): the floor, two posts and the open leaf.</summary>
    private void DrawSideDoor(Rect2 cell)
    {
        DrawRect(new Rect2(cell.Position, new Vector2(T, 5)), SpriteCatalog.RoofGrey);
        DrawRect(new Rect2(cell.Position.X, cell.End.Y - 5, T, 5), SpriteCatalog.RoofGrey);
        var leaf = new Rect2(cell.Position.X + 2, cell.Position.Y + 5, 6, T - 10);
        DrawRect(leaf, DoorWood);
        DrawRect(leaf, SpriteCatalog.Ink, false, 2);
    }

    /// <summary>The counter run: rounded ends (one mirrored), drawer fronts in between.</summary>
    private void DrawCounter(WorldMap map, SpriteCatalog art, GridPos p, Rect2 cell)
    {
        var left = map.TileAt(new GridPos(p.X - 1, p.Y)).Kind == "counter";
        var right = map.TileAt(new GridPos(p.X + 1, p.Y)).Kind == "counter";
        if (!left) art.Indoor.Draw(this, SpriteCatalog.CounterEnd, cell);
        else if (!right) art.Indoor.Draw(this, SpriteCatalog.CounterEnd, cell, flip: true);
        else art.Indoor.Draw(this, p.X % 2 == 0 ? SpriteCatalog.Counter : SpriteCatalog.CounterPlain, cell);
    }

    /// <summary>Pond: the pack's stone-rimmed edges; the pack has no plain centre, so that one is water drawn in its blues.</summary>
    private void DrawWater(WorldMap map, SpriteCatalog art, GridPos p, Rect2 cell)
    {
        bool W(int dx, int dy) => map.TileAt(new GridPos(p.X + dx, p.Y + dy)).Kind == "water";
        var top = !W(0, -1);
        var bottom = !W(0, 1);
        var left = !W(-1, 0);
        var right = !W(1, 0);
        if (!top && !bottom && !left && !right)
        {
            DrawRect(cell, SpriteCatalog.Water);
            var o = ((p.X * 7) + (p.Y * 3)) % 4 * 4f; // ripples placed by position, so neighbouring tiles differ
            DrawRect(new Rect2(cell.Position + new Vector2(4 + o, 8), new Vector2(8, 2)), SpriteCatalog.WaterRipple);
            DrawRect(new Rect2(cell.Position + new Vector2(18 - o, 22), new Vector2(8, 2)), SpriteCatalog.WaterRipple);
            return;
        }

        var index = (top, bottom, left, right) switch
        {
            (true, _, true, _) => SpriteCatalog.WaterTopLeft,
            (true, _, _, true) => SpriteCatalog.WaterTopRight,
            (true, _, _, _) => SpriteCatalog.WaterTop,
            (_, true, true, _) => SpriteCatalog.WaterBottomLeft,
            (_, true, _, true) => SpriteCatalog.WaterBottomRight,
            (_, true, _, _) => SpriteCatalog.WaterBottom,
            (_, _, true, _) => SpriteCatalog.WaterLeft,
            _ => SpriteCatalog.WaterRight,
        };
        art.City.Draw(this, index, cell);
    }
}
