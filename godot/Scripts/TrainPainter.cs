using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Draws the train and its track in code, in the packs' palette: no Kenney pack has a train, a carriage or rails
/// (docs/art-inventory.md). Seen from above at the map's three-quarter angle: a pale roof and, towards the platform,
/// a blue side with windows, yellow-edged doors and a yellow stripe, split into carriages with a cab at each end.
/// Primitives only: no allocation per frame.
/// </summary>
public static class TrainPainter
{
    private const float CarriageLength = 8 * Palette.Tile;
    private const float Gap = 4f;
    private static readonly Color Leaf = SpriteCatalog.TrainBody.Darkened(0.3f), Inside = new(0.98f, 0.86f, 0.6f);

    /// <summary>Empty track: gravel bed, wooden sleepers, two steel rails.</summary>
    public static void DrawTrack(CanvasItem c, Rect2 rect)
    {
        c.DrawRect(rect, SpriteCatalog.Gravel);
        for (var x = rect.Position.X + 3; x < rect.End.X - 4; x += 12)
            c.DrawRect(new Rect2(x, rect.Position.Y + 8, 6, rect.Size.Y - 16), SpriteCatalog.Sleeper);
        for (var r = 0; r < 2; r++)
        {
            var y = r == 0 ? rect.Position.Y + 18 : rect.End.Y - 20;
            c.DrawRect(new Rect2(rect.Position.X, y + 3, rect.Size.X, 1), SpriteCatalog.Ink);
            c.DrawRect(new Rect2(rect.Position.X, y, rect.Size.X, 3), SpriteCatalog.Steel);
        }
    }

    /// <summary>The dark mouth of the tunnel at the east end of the track.</summary>
    public static void DrawTunnel(CanvasItem c, Rect2 track)
    {
        for (var i = 0; i < 4; i++)
            c.DrawRect(new Rect2(track.End.X - 20 + (i * 5), track.Position.Y, 5, track.Size.Y), new Color(0, 0, 0, 0.25f + (0.2f * i)));
    }

    /// <summary>
    /// The train at its place in <paramref name="rect"/> (the train zone), moved <paramref name="offset"/> pixels east;
    /// what is past the zone's end is in the tunnel and not drawn. <paramref name="doors"/>: 0 closed, 1 open.
    /// </summary>
    public static void DrawTrain(CanvasItem c, Rect2 rect, float offset = 0f, float doors = 0f)
    {
        var to = new Pen(c, rect);
        var body = new Rect2(rect.Position + new Vector2(2 + Mathf.Round(offset), 4), rect.Size - new Vector2(4, 6));
        var count = Math.Max(1, (int)Math.Round(body.Size.X / CarriageLength));
        var length = (body.Size.X - (Gap * (count - 1))) / count;
        for (var i = 0; i < count; i++)
        {
            var car = new Rect2(body.Position.X + (i * (length + Gap)), body.Position.Y, length, body.Size.Y);
            DrawCarriage(to, car, i == 0, i == count - 1, doors);
            if (i > 0) to.Fill(new Rect2(car.Position.X - Gap, car.GetCenter().Y - 3, Gap, 6), SpriteCatalog.Ink);
        }
    }

    private static void DrawCarriage(Pen to, Rect2 car, bool cabWest, bool cabEast, float open)
    {
        var roofHeight = Mathf.Round(car.Size.Y * 0.5f);
        var side = new Rect2(car.Position.X, car.Position.Y + roofHeight, car.Size.X, car.Size.Y - roofHeight);
        to.Fill(new Rect2(car.Position, new Vector2(car.Size.X, roofHeight)), SpriteCatalog.TrainRoof);
        to.Fill(new Rect2(car.Position.X + 2, car.Position.Y + 2, car.Size.X - 4, 2), SpriteCatalog.RoofRim);
        to.Fill(new Rect2(car.Position.X + 24, car.Position.Y + 8, car.Size.X - 48, roofHeight - 14), SpriteCatalog.RoofShade);
        to.Fill(side, SpriteCatalog.TrainBody);

        for (var x = side.Position.X + 8; x < side.End.X - 18; x += 20)
            to.Fill(new Rect2(x, side.Position.Y + 4, 12, 8), SpriteCatalog.Glass);
        to.Fill(new Rect2(side.Position.X, side.End.Y - 7, side.Size.X, 2), SpriteCatalog.TrainStripe);
        for (var d = 0; d < 2; d++)
        {
            var at = d == 0 ? 0.25f : 0.75f;
            var door = new Rect2(side.Position.X + (side.Size.X * at) - 8, side.Position.Y + 1, 16, side.Size.Y - 1);
            to.Fill(door, Inside);
            // Two leaves slide apart along the carriage.
            var slide = Mathf.Round(7f * open);
            DrawLeaf(to, new Rect2(door.Position.X - slide, door.Position.Y, 8, door.Size.Y));
            DrawLeaf(to, new Rect2(door.Position.X + 8 + slide, door.Position.Y, 8, door.Size.Y));
            to.Frame(door, SpriteCatalog.TrainStripe, 2);
        }

        if (cabWest) DrawCab(to, new Rect2(car.Position.X, car.Position.Y, 10, car.Size.Y), side.Position.Y);
        if (cabEast) DrawCab(to, new Rect2(car.End.X - 10, car.Position.Y, 10, car.Size.Y), side.Position.Y);
        to.Frame(car, SpriteCatalog.Ink, 2);
    }

    private static void DrawLeaf(Pen to, Rect2 leaf)
    {
        to.Fill(leaf, Leaf);
        to.Fill(new Rect2(leaf.Position.X + 2, leaf.Position.Y + 3, 4, 8), SpriteCatalog.Glass);
    }

    private static void DrawCab(Pen to, Rect2 cab, float sideTop)
    {
        to.Fill(cab, SpriteCatalog.TrainStripe);
        to.Fill(new Rect2(cab.Position.X + 2, sideTop + 3, 6, 10), SpriteCatalog.Ink);
    }

    /// <summary>
    /// Draws rectangles cut off at the zone. By hand, not with a clipping control: that clips to an upright screen
    /// rectangle, and the camera tilts with tension.
    /// </summary>
    private readonly struct Pen
    {
        private readonly CanvasItem _canvas;
        private readonly Rect2 _clip;

        public Pen(CanvasItem canvas, Rect2 clip) => (_canvas, _clip) = (canvas, clip);

        public void Fill(Rect2 rect, Color color)
        {
            var seen = rect.Intersection(_clip);
            if (seen.HasArea()) _canvas.DrawRect(seen, color);
        }

        public void Frame(Rect2 r, Color color, float width)
        {
            var half = width / 2;
            Fill(new Rect2(r.Position.X - half, r.Position.Y - half, r.Size.X + width, width), color);
            Fill(new Rect2(r.Position.X - half, r.End.Y - half, r.Size.X + width, width), color);
            Fill(new Rect2(r.Position.X - half, r.Position.Y - half, width, r.Size.Y + width), color);
            Fill(new Rect2(r.End.X - half, r.Position.Y - half, width, r.Size.Y + width), color);
        }
    }
}
