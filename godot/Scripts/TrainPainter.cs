using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Draws the train and its track in code, in the packs' palette: no Kenney pack has a train, a carriage or rails
/// (docs/art-inventory.md). Seen from above at the map's three-quarter angle: a pale roof and, towards the platform,
/// a blue side with windows, yellow-edged doors and a yellow stripe, split into carriages with a cab at the east end.
/// Primitives only: no allocation per frame.
/// </summary>
public static class TrainPainter
{
    private const float CarriageLength = 8 * Palette.Tile;
    private const float Gap = 4f;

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

    /// <summary>The train standing at the platform, filling <paramref name="rect"/> (the train zone).</summary>
    public static void DrawTrain(CanvasItem c, Rect2 rect)
    {
        var body = new Rect2(rect.Position + new Vector2(2, 4), rect.Size - new Vector2(4, 6));
        var count = Math.Max(1, (int)Math.Round(body.Size.X / CarriageLength));
        var length = (body.Size.X - (Gap * (count - 1))) / count;
        for (var i = 0; i < count; i++)
        {
            var car = new Rect2(body.Position.X + (i * (length + Gap)), body.Position.Y, length, body.Size.Y);
            DrawCarriage(c, car, cab: i == count - 1);
            if (i > 0) c.DrawRect(new Rect2(car.Position.X - Gap, car.GetCenter().Y - 3, Gap, 6), SpriteCatalog.Ink);
        }
    }

    private static void DrawCarriage(CanvasItem c, Rect2 car, bool cab)
    {
        var roofHeight = Mathf.Round(car.Size.Y * 0.5f);
        var side = new Rect2(car.Position.X, car.Position.Y + roofHeight, car.Size.X, car.Size.Y - roofHeight);
        c.DrawRect(new Rect2(car.Position, new Vector2(car.Size.X, roofHeight)), SpriteCatalog.TrainRoof);
        c.DrawRect(new Rect2(car.Position.X + 2, car.Position.Y + 2, car.Size.X - 4, 2), SpriteCatalog.RoofRim);
        c.DrawRect(new Rect2(car.Position.X + 24, car.Position.Y + 8, car.Size.X - 48, roofHeight - 14), SpriteCatalog.RoofShade);
        c.DrawRect(side, SpriteCatalog.TrainBody);

        for (var x = side.Position.X + 8; x < side.End.X - 18; x += 20)
            c.DrawRect(new Rect2(x, side.Position.Y + 4, 12, 8), SpriteCatalog.Glass);
        c.DrawRect(new Rect2(side.Position.X, side.End.Y - 7, side.Size.X, 2), SpriteCatalog.TrainStripe);
        for (var d = 0; d < 2; d++)
        {
            var at = d == 0 ? 0.25f : 0.75f;
            var door = new Rect2(side.Position.X + (side.Size.X * at) - 8, side.Position.Y + 1, 16, side.Size.Y - 1);
            c.DrawRect(door, SpriteCatalog.TrainBody.Darkened(0.3f));
            c.DrawRect(new Rect2(door.Position.X + 3, door.Position.Y + 3, 10, 8), SpriteCatalog.Glass);
            c.DrawRect(door, SpriteCatalog.TrainStripe, false, 2);
        }

        if (cab)
        {
            c.DrawRect(new Rect2(car.End.X - 10, car.Position.Y, 10, car.Size.Y), SpriteCatalog.TrainStripe);
            c.DrawRect(new Rect2(car.End.X - 8, side.Position.Y + 3, 6, 10), SpriteCatalog.Ink);
        }

        c.DrawRect(car, SpriteCatalog.Ink, false, 2);
    }
}
