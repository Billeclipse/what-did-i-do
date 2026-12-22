using Godot;
using Wdid.Core.Summary;

namespace Wdid.Presentation;

/// <summary>
/// Keeps the player's <see cref="DreamRecords"/> in <c>user://records.json</c>. Nothing that is wrong with that file ever
/// reaches the game: it then starts with no records, and an unreadable file is set aside as <c>records.broken.json</c>
/// before a new one is written.
/// </summary>
public static class RecordsFile
{
    public const string DefaultPath = "user://records.json";

    public static DreamRecords Load(string path = DefaultPath)
    {
        var file = ProjectSettings.GlobalizePath(path);
        try
        {
            if (!System.IO.File.Exists(file)) return DreamRecords.Empty;
            var records = DreamRecords.Parse(System.IO.File.ReadAllText(file), out var intact);
            if (intact) return records;
            System.IO.File.Copy(file, System.IO.Path.ChangeExtension(file, ".broken.json"), overwrite: true);
            GD.Print($"{file} was damaged; kept what could be read and a copy of it next to it.");
            return records;
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not read {file}: {e.Message}");
            return DreamRecords.Empty;
        }
    }

    public static void Save(DreamRecords records, string path = DefaultPath)
    {
        var file = ProjectSettings.GlobalizePath(path);
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            System.IO.File.WriteAllText(file + ".tmp", records.ToJson());
            System.IO.File.Move(file + ".tmp", file, overwrite: true); // whole or not at all
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not save the records to {file}: {e.Message}");
        }
    }
}
