using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>Keeps the player's <see cref="DreamRecords"/> in <c>user://records.json</c>, with <see cref="SafeFile"/>'s care.</summary>
public static class RecordsFile
{
    public const string DefaultPath = "user://records.json";

    public static DreamRecords Load(string path = DefaultPath) => SafeFile.Load(path, DreamRecords.Empty, DreamRecords.Parse);

    public static void Save(DreamRecords records, string path = DefaultPath) => SafeFile.Save(path, records.ToJson());
}
