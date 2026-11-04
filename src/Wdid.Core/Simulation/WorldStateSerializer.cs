using System.Text.Json;
using Wdid.Core.Config;
using Wdid.Core.State;

namespace Wdid.Core.Simulation;

/// <summary>Saves and loads <see cref="WorldState"/> as JSON (the foundation for save games and replays).</summary>
public static class WorldStateSerializer
{
    public static string Serialize(WorldState state, bool indented = false) =>
        JsonSerializer.Serialize(state, WdidJson.CreateOptions(indented));

    public static WorldState Deserialize(string json) =>
        JsonSerializer.Deserialize<WorldState>(json, WdidJson.CreateOptions())
        ?? throw new InvalidDataException("World state JSON is empty.");
}
