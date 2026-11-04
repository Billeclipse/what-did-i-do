using Wdid.Core.Config;

namespace Wdid.Core.Scripting;

/// <summary>A named, ordered list of <see cref="ScriptStep"/>s loaded from JSON (e.g. <c>scripts/chaotic.json</c>).</summary>
public sealed record CommandScript
{
    public required string Name { get; init; }
    public string Description { get; init; } = "";

    /// <summary>Hard stop for the whole run.</summary>
    public float MaxSeconds { get; init; } = 600;
    public required IReadOnlyList<ScriptStep> Steps { get; init; }

    public static CommandScript Load(string path) => GameDataLoader.Parse<CommandScript>(File.ReadAllText(path), path);
    public static CommandScript Parse(string json, string sourceName = "script") => GameDataLoader.Parse<CommandScript>(json, sourceName);
}
