using System.Reflection;
using System.Security.Cryptography;
using System.Text;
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

    /// <summary>Optional in a folder: data recorded before layers existed has none and is one unmodified layer.</summary>
    public const string LayersFile = "layers.json";

    /// <summary>Optional in a folder, like <see cref="LayersFile"/>.</summary>
    public const string VerdictsFile = "verdicts.json";

    /// <summary>Optional in a folder, like <see cref="LayersFile"/>.</summary>
    public const string RolesFile = "roles.json";

    /// <summary>Optional in a folder, like <see cref="LayersFile"/>.</summary>
    public const string HintsFile = "hints.json";

    /// <summary>
    /// Optional in a folder, like <see cref="LayersFile"/>, and left out of the data version: it only words the final
    /// screen, so changing it must not refuse a recording.
    /// </summary>
    public const string TitlesFile = "titles.json";

    /// <summary>Loads the embedded default data and validates it.</summary>
    public static GameConfig LoadDefault() => Build(ReadEmbedded, _ => true);

    /// <summary>Loads data from a folder containing the four JSON files (and optionally <see cref="LayersFile"/>, <see cref="VerdictsFile"/>, <see cref="RolesFile"/>, <see cref="HintsFile"/> and <see cref="TitlesFile"/>) and validates it.</summary>
    public static GameConfig LoadFromDirectory(string directory) =>
        Build(name => File.ReadAllText(Path.Combine(directory, name)), name => File.Exists(Path.Combine(directory, name)));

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

    /// <summary>
    /// First 12 hex digits of SHA-256 over the four files (CRLF → LF, so Windows and Linux checkouts agree), followed by
    /// the optional files that are present — a data set without them keeps the version it always had.
    /// </summary>
    public static string DataVersionOf(string balance, string norms, string mission, string level, params (string Name, string? Text)[] optional)
    {
        var parts = new List<string> { balance, norms, mission, level };
        foreach (var (name, content) in optional)
            if (content is not null) parts.Add(name + "\n" + content);
        var text = string.Join("\n\u0000\n", parts.Select(t => t.Replace("\r\n", "\n")));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12].ToLowerInvariant();
    }

    private static GameConfig Build(Func<string, string> read, Func<string, bool> exists)
    {
        var (balance, norms, mission, level) = (read(BalanceFile), read(NormsFile), read(MissionFile), read(LevelFile));
        var layers = exists(LayersFile) ? read(LayersFile) : null;
        var verdicts = exists(VerdictsFile) ? read(VerdictsFile) : null;
        var roles = exists(RolesFile) ? read(RolesFile) : null;
        var hints = exists(HintsFile) ? read(HintsFile) : null;
        var config = new GameConfig
        {
            Balance = Parse<BalanceConfig>(balance, BalanceFile),
            Norms = Parse<NormsConfig>(norms, NormsFile),
            Mission = Parse<MissionConfig>(mission, MissionFile),
            Level = Parse<LevelConfig>(level, LevelFile),
            Layers = layers is null ? null : Parse<LayersConfig>(layers, LayersFile),
            Verdicts = verdicts is null ? null : Parse<VerdictsConfig>(verdicts, VerdictsFile),
            Roles = roles is null ? null : Parse<RolesConfig>(roles, RolesFile),
            Hints = hints is null ? null : Parse<HintsConfig>(hints, HintsFile),
            Titles = exists(TitlesFile) ? Parse<TitlesConfig>(read(TitlesFile), TitlesFile) : null,
            DataVersion = DataVersionOf(balance, norms, mission, level, (LayersFile, layers), (VerdictsFile, verdicts), (RolesFile, roles), (HintsFile, hints)),
        };
        var errors = ConfigValidator.Validate(config);
        if (errors.Count > 0)
            throw new InvalidDataException("Invalid game data:\n - " + string.Join("\n - ", errors));
        return config;
    }
}
