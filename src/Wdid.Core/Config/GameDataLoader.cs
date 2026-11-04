using System.Reflection;
using System.Text.Json;

namespace Wdid.Core.Config;

/// <summary>
/// Loads <see cref="GameConfig"/> from the JSON files in <c>Wdid.Core/Data</c> — either the copies embedded in the
/// assembly (default, works in Godot exports) or a folder on disk (for overrides and tuning).
/// </summary>
public static class GameDataLoader
{
    /// <summary>File names of the default data set.</summary>
    public const string BalanceFile = "balance.json";
    public const string NormsFile = "norms.json";
    public const string MissionFile = "mission_briefcase.json";
    public const string LevelFile = "level_cafe_dream.json";

    /// <summary>Loads the embedded default data and validates it.</summary>
    public static GameConfig LoadDefault() => Build(ReadEmbedded);

    /// <summary>Loads data from a folder containing the four JSON files and validates it.</summary>
    public static GameConfig LoadFromDirectory(string directory) =>
        Build(name => File.ReadAllText(Path.Combine(directory, name)));

    /// <summary>Deserializes one JSON document with the shared options; throws with the file name on failure.</summary>
    public static T Parse<T>(string json, string sourceName)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, WdidJson.CreateOptions())
                   ?? throw new InvalidDataException($"{sourceName}: document is empty.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{sourceName}: {e.Message}", e);
        }
    }

    /// <summary>Reads one embedded default data file as text.</summary>
    public static string ReadEmbedded(string fileName)
    {
        var assembly = typeof(GameDataLoader).Assembly;
        var resource = $"Wdid.Core.Data.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resource)
                           ?? throw new FileNotFoundException($"Embedded data '{resource}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static GameConfig Build(Func<string, string> read)
    {
        var config = new GameConfig
        {
            Balance = Parse<BalanceConfig>(read(BalanceFile), BalanceFile),
            Norms = Parse<NormsConfig>(read(NormsFile), NormsFile),
            Mission = Parse<MissionConfig>(read(MissionFile), MissionFile),
            Level = Parse<LevelConfig>(read(LevelFile), LevelFile),
        };
        var errors = ConfigValidator.Validate(config);
        if (errors.Count > 0)
            throw new InvalidDataException("Invalid game data:\n - " + string.Join("\n - ", errors));
        return config;
    }
}
