using System.Text.Json;
using Wdid.Core.Config;

namespace Wdid.Core.MiniGames;

/// <summary>Shared JSON helpers for mini-game state blobs.</summary>
public static class MiniGameJson
{
    public static string Save<T>(T state) => JsonSerializer.Serialize(state, WdidJson.CreateOptions());

    public static T Load<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, WdidJson.CreateOptions()) ?? throw new InvalidDataException("Empty mini-game state.");
}
