using System.Text.Json;
using Wdid.Core.Config;

namespace Wdid.Core.Recording;

/// <summary>
/// A real (or scripted) run as data: seed, data version and every command with its tick — enough to reproduce the run
/// exactly, because the simulation is deterministic. Written by the game (<c>user://recordings</c>), replayed by SimRunner.
/// </summary>
public sealed record RunRecording
{
    /// <summary>Version of this file format.</summary>
    public const int CurrentFormat = 1;

    public int Format { get; init; } = CurrentFormat;
    public required ulong Seed { get; init; }
    public required string DataVersion { get; init; }

    /// <summary>The layer the run started in (1-based; the game always starts in 1, tools may start deeper).</summary>
    public int StartLayer { get; init; } = 1;

    /// <summary>The verdict carry the start layer was played under (tools only; the game starts without one).</summary>
    public string? StartCarry { get; init; }

    /// <summary>When the run started (local time as the recorder's host reported it; informational only).</summary>
    public string RecordedAt { get; init; } = "";

    /// <summary>
    /// The build (git commit, see <see cref="BuildInfo"/>) the run was recorded with; empty for recordings made before
    /// recordings stored it, or by a build without git information.
    /// </summary>
    public string Build { get; init; } = "";
    public required IReadOnlyList<RecordedCommand> Commands { get; init; }
    public required RunSummary Summary { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, WdidJson.CreateOptions(indented: true));

    public static RunRecording Parse(string json, string sourceName = "recording")
    {
        var recording = GameDataLoader.Parse<RunRecording>(json, sourceName);
        if (recording.Format != CurrentFormat)
            throw new InvalidDataException($"{sourceName}: recording format {recording.Format} is not supported (expected {CurrentFormat}).");
        return recording;
    }

    public static RunRecording Load(string path) => Parse(File.ReadAllText(path), path);
}
