using Godot;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>Placeholder colours for tiles, zones and NPC states (presentation only).</summary>
public static class Palette
{
    public const float Tile = 32f;

    public static readonly Color Background = new(0.07f, 0.07f, 0.1f);
    public static readonly Color Wall = new(0.16f, 0.15f, 0.2f);
    public static readonly Color Hedge = new(0.12f, 0.3f, 0.15f);
    public static readonly Color Tree = new(0.1f, 0.35f, 0.14f);
    public static readonly Color Water = new(0.2f, 0.4f, 0.7f);
    public static readonly Color Furniture = new(0.52f, 0.34f, 0.2f);
    public static readonly Color Counter = new(0.42f, 0.28f, 0.18f);
    public static readonly Color Barrier = new(0.85f, 0.7f, 0.15f);
    public static readonly Color Gate = new(0.55f, 0.75f, 0.55f);
    public static readonly Color Kiosk = new(0.45f, 0.3f, 0.5f);
    public static readonly Color Door = new(0.75f, 0.6f, 0.4f);
    public static readonly Color Player = new(0.95f, 0.95f, 1f);

    public static Color Zone(string? zoneId) => zoneId switch
    {
        "street" => new Color(0.3f, 0.3f, 0.33f),
        "service_alley" => new Color(0.26f, 0.25f, 0.27f),
        "cafe" => new Color(0.62f, 0.52f, 0.4f),
        "cafe_queue" => new Color(0.66f, 0.56f, 0.44f),
        "kitchen" => new Color(0.42f, 0.48f, 0.55f),
        "restroom" => new Color(0.5f, 0.6f, 0.62f),
        "park" => new Color(0.3f, 0.5f, 0.28f),
        "station" => new Color(0.55f, 0.55f, 0.58f),
        "station_gates" => new Color(0.6f, 0.6f, 0.62f),
        "platform" => new Color(0.4f, 0.4f, 0.45f),
        "train" => new Color(0.2f, 0.2f, 0.24f),
        _ => new Color(0.35f, 0.35f, 0.35f),
    };

    public static Color Mood(NpcMood mood) => mood switch
    {
        NpcMood.Friendly => new Color(0.3f, 0.85f, 0.4f),
        NpcMood.Uneasy => new Color(0.95f, 0.88f, 0.25f),
        NpcMood.Suspicious => new Color(0.98f, 0.55f, 0.15f),
        NpcMood.Hostile => new Color(0.95f, 0.15f, 0.15f),
        NpcMood.Searching => new Color(0.65f, 0.3f, 0.9f),
        NpcMood.Calming => new Color(0.35f, 0.75f, 0.9f),
        _ => Colors.White,
    };

    /// <summary>A shocked witness and the alarm it raises (the one colour no mood uses).</summary>
    public static readonly Color Alarm = new(1f, 1f, 1f);

    /// <summary>A place to hide while the dream hunts (the HUD's "hidden" blue).</summary>
    public static readonly Color Refuge = new(0.45f, 0.9f, 1f);

    /// <summary>Where the current mission step wants the player to go.</summary>
    public static readonly Color Goal = new(1f, 0.86f, 0.35f);

    /// <summary>The lantern of a Projection that searches hiding places.</summary>
    public static readonly Color Lantern = new(1f, 0.86f, 0.45f);

    /// <summary>Colour of "someone is watching": the watcher's mood, or a calm pale blue while they are all friendly.</summary>
    public static Color Watch(NpcMood worst) => worst == NpcMood.Friendly ? new Color(0.75f, 0.85f, 1f) : Mood(worst);

    /// <summary>Colour of a noticed act by how many saw it: one = yellow, two or three = orange, a crowd = red.</summary>
    public static Color Witnesses(int count) => count switch
    {
        <= 1 => new Color(1f, 0.9f, 0.3f),
        <= 3 => new Color(1f, 0.55f, 0.15f),
        _ => new Color(1f, 0.2f, 0.2f),
    };

    /// <summary>The player's marker (ground ring and chevron): a pink no mood, witness count, uniform or alarm uses.</summary>
    public static readonly Color PlayerMarker = new(1f, 0.42f, 0.78f);

    /// <summary>
    /// The dusk of a dream layer (design-art A4): the ambient light the map is multiplied by and how grey it turns. Layer 1
    /// warm, layer 2 cold blue, layer 3 and deeper desaturated (reds kept). Every tint stays at 45 % brightness or more, so
    /// the map always reads.
    /// </summary>
    public static (Color Ambient, float Desaturate) Dusk(int layer) => layer switch
    {
        <= 1 => (new Color(0.62f, 0.5f, 0.4f), 0f),
        2 => (new Color(0.4f, 0.48f, 0.66f), 0f),
        _ => (new Color(0.52f, 0.47f, 0.47f), 0.8f),
    };

    /// <summary>
    /// A cone's light (rgb = how much of the map's colour it lets through): warm lamplight for a calm gaze, brighter while
    /// it holds the player; the mood's colour once it means trouble. All below the dusk shader's cap.
    /// </summary>
    public static Color ConeLight(NpcMood mood, bool seesPlayer)
    {
        if (mood == NpcMood.Friendly)
        {
            var s = seesPlayer ? 0.9f : 0.72f;
            return new Color(s, s * 0.88f, s * 0.68f);
        }

        var m = Mood(mood);
        return new Color(0.35f + (0.6f * m.R), 0.35f + (0.6f * m.G), 0.35f + (0.6f * m.B));
    }

    /// <summary>Converts a Core world position (tiles) to pixels.</summary>
    public static Vector2 ToPixels(Wdid.Core.Geometry.Vec2 p) => new(p.X * Tile, p.Y * Tile);
}
