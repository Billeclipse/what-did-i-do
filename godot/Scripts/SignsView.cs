using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// The town's signs (design-art G4), in place of the floor labels G3 removed: "ORDER" over the café counter, "STAFF ONLY"
/// at each door into the kitchen from the café, "STATION" over the station hall's street entrance. Found once from the
/// level (the counter prop, door tiles and the zone they lead into), so they follow the map if it changes. Drawn after
/// the dusk and before the people, so they are never half-hidden and nobody walks under them. Allocates nothing per frame.
/// </summary>
public partial class SignsView : Node2D
{
    private const float T = Palette.Tile;
    private const int FontSize = 16;
    private readonly List<(string Text, Vector2 Centre)> _signs = new();

    /// <summary>The signs placed, by text (read by the smoke test).</summary>
    public IReadOnlyList<(string Text, Vector2 Centre)> Signs => _signs;

    public void Bind(World world)
    {
        foreach (var prop in world.Config.Level.Props)
            if (prop.Kind == "counter") _signs.Add(("ORDER", new Vector2((prop.X + 0.5f) * T, (prop.Y + 0.55f) * T))); // on the counter's front
        var map = world.Map;
        var station = new List<GridPos>();
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var p = new GridPos(x, y);
            var tile = map.TileAt(p);
            if (tile.Kind != "door") continue;
            if (tile.ZoneId == "kitchen" && map.TileAt(new GridPos(x, y + 1)).ZoneId == "cafe")
                _signs.Add(("STAFF ONLY", new Vector2((x + 0.5f) * T, (y * T) + 9))); // on the wall over the door
            if (tile.ZoneId == "station") station.Add(p);
        }

        // The hall entrance: the lowest row of station doors (the street side), sign centred over them.
        if (station.Count > 0)
        {
            var row = station.Max(d => d.Y);
            var doors = station.Where(d => d.Y == row).ToList();
            _signs.Add(("STATION", new Vector2(((float)doors.Average(d => d.X) + 0.5f) * T, (row * T) - 6)));
        }
    }

    public override void _Draw()
    {
        foreach (var (text, centre) in _signs)
        {
            var width = UiSkin.Pixel.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize).X;
            var plate = new Rect2(centre.X - (width / 2) - 5, centre.Y - 11, width + 10, 18);
            DrawStyleBox(UiSkin.Inlay, plate);
            DrawString(UiSkin.Pixel, new Vector2(plate.Position.X + 5, centre.Y + 4), text, HorizontalAlignment.Left, -1, FontSize, new Color(1f, 0.86f, 0.5f));
        }
    }
}
