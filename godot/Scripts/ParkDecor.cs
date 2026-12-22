using Wdid.Core.Geometry;
using Wdid.Core.Map;

namespace Wdid.Presentation;

/// <summary>
/// Plans the park's flat decoration from the map, so it follows the level data instead of a hand list: gravel paths from
/// every gap in the hedge down to a cross path below the pond, a path ring round the pond, 2 × 1 flower beds on open
/// grass, and trees on the park's outer walls. Only walkable grass is painted (paths and beds do not block in Core);
/// trees go on wall tiles only, so nothing looks solid that is not. Computed once when the map is bound.
/// </summary>
public static class ParkDecor
{
    public const byte None = 0, Path = 1, Bed = 2, BorderTree = 3;

    private const string Park = "park";

    public static byte[] Plan(WorldMap map)
    {
        var plan = new byte[map.Width * map.Height];
        var lowestWater = -1;
        var hedgeRow = -1;
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var kind = map.TileAt(new GridPos(x, y)).Kind;
            if (kind == "water") lowestWater = y;
            if (kind == "hedge" && hedgeRow < 0) hedgeRow = y;
        }

        if (hedgeRow < 0) return plan;
        var crossRow = lowestWater >= 0 ? lowestWater + 1 : (hedgeRow + map.Height) / 2;
        var first = int.MaxValue;
        var last = -1;
        // One path down the middle of each gap in the hedge.
        for (var x = 0; x < map.Width; x++)
        {
            if (!IsGrass(map, x, hedgeRow) || IsGrass(map, x - 1, hedgeRow)) continue;
            var end = x;
            while (IsGrass(map, end + 1, hedgeRow)) end++;
            var centre = (x + end) / 2;
            first = Math.Min(first, centre);
            last = Math.Max(last, centre);
            for (var y = hedgeRow; y <= crossRow; y++) Mark(map, plan, centre, y, Path);
        }

        for (var x = first; x <= last; x++) Mark(map, plan, x, crossRow, Path);
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            if (NextToWater(map, x, y)) Mark(map, plan, x, y, Path);
        }

        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x + 1 < map.Width; x++)
        {
            if (Hash(x, y) % 23 != 0 || !OpenGrass(map, plan, x, y) || !OpenGrass(map, plan, x + 1, y)) continue;
            plan[(y * map.Width) + x] = plan[(y * map.Width) + x + 1] = Bed;
        }

        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var border = x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1;
            if (border && map.TileAt(new GridPos(x, y)).Kind == "wall" && TouchesPark(map, x, y)) plan[(y * map.Width) + x] = BorderTree;
        }

        return plan;
    }

    /// <summary>Position hash for scattering (deterministic, so the park looks the same every run).</summary>
    public static int Hash(int x, int y) => (int)((((uint)x * 73856093u) ^ ((uint)y * 19349663u)) % 1000u);

    private static bool IsGrass(WorldMap map, int x, int y)
    {
        var tile = map.TileAt(new GridPos(x, y));
        return tile.Kind == "floor" && tile.ZoneId == Park;
    }

    private static void Mark(WorldMap map, byte[] plan, int x, int y, byte what)
    {
        if (IsGrass(map, x, y)) plan[(y * map.Width) + x] = what;
    }

    private static bool NextToWater(WorldMap map, int x, int y)
    {
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (map.TileAt(new GridPos(x + dx, y + dy)).Kind == "water") return true;
        }

        return false;
    }

    /// <summary>Grass with only grass (no path, bench, tree or hedge) all round it: room for a bed.</summary>
    private static bool OpenGrass(WorldMap map, byte[] plan, int x, int y)
    {
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            if (!IsGrass(map, x + dx, y + dy) || plan[((y + dy) * map.Width) + x + dx] != None) return false;
        }

        return true;
    }

    private static bool TouchesPark(WorldMap map, int x, int y) =>
        map.TileAt(new GridPos(x - 1, y)).ZoneId == Park || map.TileAt(new GridPos(x + 1, y)).ZoneId == Park
        || map.TileAt(new GridPos(x, y - 1)).ZoneId == Park || map.TileAt(new GridPos(x, y + 1)).ZoneId == Park;
}
