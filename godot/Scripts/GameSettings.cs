using System.Text.Json;
using Wdid.Core.Config;

namespace Wdid.Presentation;

/// <summary>
/// What the player chose on the options screen, kept in <c>user://settings.json</c> with <see cref="SafeFile"/>'s care.
/// Volumes are 0..100, as they are shown.
/// </summary>
public sealed record GameSettings
{
    public const string DefaultPath = "user://settings.json";

    public int Master { get; init; } = 80;
    public int Effects { get; init; } = 100;
    public int Ambience { get; init; } = 100;
    public bool Muted { get; init; }
    public bool Fullscreen { get; init; }

    /// <summary>Reads saved settings; a volume that makes no sense is pulled into range and reported as not intact.</summary>
    public static GameSettings Parse(string text, out bool intact)
    {
        intact = false;
        try
        {
            if (string.IsNullOrWhiteSpace(text) || JsonSerializer.Deserialize<GameSettings>(text, WdidJson.CreateOptions()) is not { } read) return new GameSettings();
            var sound = read with { Master = Volume(read.Master), Effects = Volume(read.Effects), Ambience = Volume(read.Ambience) };
            intact = sound == read;
            return sound;
        }
        catch (JsonException)
        {
            return new GameSettings();
        }
    }

    public static GameSettings Load(string path = DefaultPath) => SafeFile.Load(path, new GameSettings(), Parse);

    public void Save(string path = DefaultPath) => SafeFile.Save(path, JsonSerializer.Serialize(this, WdidJson.CreateOptions(indented: true)));

    private static int Volume(int value) => Math.Clamp(value, 0, 100);
}
