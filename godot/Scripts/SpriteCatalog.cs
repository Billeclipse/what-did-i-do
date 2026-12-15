using Godot;

namespace Wdid.Presentation;

/// <summary>
/// The one place that says which picture a game thing gets (design-art A3, indices from docs/art-inventory.md): floors
/// by zone, wall faces, doors, furniture, props, hiding spots, and the pack-palette colours of the pieces no pack has
/// (roofs, water centre, train, rails, clock). Views ask the catalog, so swapping a sprite is a one-line change here.
/// </summary>
public sealed class SpriteCatalog
{
    // Roguelike City (CITY).
    public const int BrickFacade = 186, StoneFacade = 190;
    public const int WoodDoor = 982, RestroomDoor = 1019, GlassDoor = 800;
    public const int Tree = 438, Bush = 512, Grass = 888, BenchLeft = 572, BenchRight = 573;
    public const int Lamp = 599, Kiosk = 550, Barrier = 209, Gate = 283, PhoneBooth = 282;
    public const int Platform = 14;

    // CITY grey flat roof (9-slice) with two rooftop fittings, and a glass shop front (left / middle / right).
    public const int RoofTopLeft = 8, RoofTopRight = 9, RoofTop = 10, RoofLeft = 11, RoofCentre = 14;
    public const int RoofBottomLeft = 45, RoofBottomRight = 46, RoofBottom = 47, RoofRight = 48, RoofVent = 51, RoofHatch = 52;
    public const int ShopLeft = 383, ShopMiddle = 384, ShopRight = 385;

    // Park decoration: gravel path, bare earth for flower beds, a second tree for border rows.
    public const int GravelPath = 894, Earth = 892, TreeDark = 440;
    public const int WaterTopLeft = 174, WaterTop = 175, WaterTopRight = 176, WaterLeft = 211, WaterRight = 213;
    public const int WaterBottomLeft = 248, WaterBottom = 249, WaterBottomRight = 250;

    // Roguelike Indoor (IND).
    public const int Table = 59, CounterEnd = 413, Counter = 325, CounterPlain = 414, Cupboard = 417, Toilet = 416, Bun = 98;
    public const int Sink = 332, Stove = 392, Oven = 393, Drawers = 352;

    // RPG Urban Pack (URB): a walker facing down is row 3k, column 24.
    public const int UrbanColumns = 27;

    /// <summary>Pack-palette colours for the code-drawn pieces (sampled from the sheets).</summary>
    public static readonly Color RoofRed = new(0.61f, 0.38f, 0.34f), RoofGrey = new(0.47f, 0.48f, 0.49f);
    public static readonly Color RoofRim = new(1f, 1f, 1f, 0.16f), RoofShade = new(0f, 0f, 0f, 0.22f);
    public static readonly Color Water = new(0.43f, 0.81f, 0.85f), WaterRipple = new(0.6f, 0.9f, 0.93f);
    public static readonly Color Brass = new(0.94f, 0.73f, 0f), Ink = new(0.13f, 0.13f, 0.15f);
    public static readonly Color Steel = new(0.82f, 0.84f, 0.88f), Gravel = new(0.36f, 0.34f, 0.32f), Sleeper = new(0.45f, 0.33f, 0.24f);
    public static readonly Color TrainRoof = new(0.75f, 0.76f, 0.78f), TrainBody = new(0.25f, 0.36f, 0.5f);
    public static readonly Color TrainStripe = new(0.94f, 0.73f, 0f), SafetyLine = new(0.94f, 0.73f, 0f), Glass = new(0.82f, 0.84f, 0.88f);
    public static readonly Color FlowerPink = new(0.93f, 0.56f, 0.7f), FlowerYellow = new(0.98f, 0.86f, 0.38f);
    public static readonly Color FlowerWhite = new(0.95f, 0.95f, 0.9f), Leaf = new(0.3f, 0.55f, 0.28f);
    public static readonly Color ClockFace = new(0.93f, 0.93f, 0.9f), ClockRim = new(0.35f, 0.37f, 0.4f);

    public SpriteCatalog()
    {
        City = SpriteSheet.Load("res://assets/roguelike-city/roguelikeCity_magenta.png", 17, 37);
        Indoor = SpriteSheet.Load("res://assets/roguelike-indoor/roguelikeIndoor_transparent.png", 17, 27);
        Urban = SpriteSheet.Load("res://assets/rpg-urban-pack/tilemap_packed.png", 16, UrbanColumns);
    }

    public SpriteSheet City { get; }
    public SpriteSheet Indoor { get; }
    public SpriteSheet Urban { get; }

    /// <summary>
    /// CITY floor of a zone. Pavers use the centre of
    /// their 3 × 3 set (741, 744, 747): the edge pieces carry a dark corner pixel that shows as dots across a floor.
    /// </summary>
    public static int Floor(string? zone) => zone switch
    {
        "street" => 741,
        "service_alley" => 714,
        "cafe" => 170,
        "cafe_queue" => 744,
        "kitchen" => 747,
        "restroom" => 710,
        "park" => Grass,
        "station" => 16,
        "station_gates" => 17,
        "platform" => Platform,
        "train" => 714,
        _ => 741,
    };

    /// <summary>CITY door seen from the front, by the zone it leads into.</summary>
    public static int Door(string? zone) => zone switch { "station" => GlassDoor, "restroom" => RestroomDoor, _ => WoodDoor };

    /// <summary>Kitchen fittings shown on the kitchen's north wall, left to right (walls only, so they never look walkable).</summary>
    public static int KitchenFitting(int column) => (column % 4) switch { 0 => Sink, 1 => Stove, 2 => Oven, _ => Drawers };

    /// <summary>A URB walker facing down, by body (0–5).</summary>
    public static int WalkerDown(int body) => (3 * body * UrbanColumns) + 24;
}
