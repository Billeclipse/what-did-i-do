using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wdid.Core.Config;

/// <summary>
/// The one place that defines how Core reads and writes JSON (config, scripts, saved state),
/// so every file in the project follows the same conventions.
/// </summary>
public static class WdidJson
{
    /// <summary>Creates options: camelCase, comments and trailing commas allowed, enums as strings, unknown keys rejected.</summary>
    public static JsonSerializerOptions CreateOptions(bool indented = false)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = indented,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            // A misspelt key in a data file must fail loudly instead of silently using a default.
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
