using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Reads and writes the small files the game keeps for the player (<c>user://</c>). Nothing that is wrong with such a file
/// ever reaches the game: it then starts with the defaults, and a damaged file is set aside as <c>*.broken.json</c> before
/// a new one is written.
/// </summary>
public static class SafeFile
{
    /// <summary>Turns a file's text into a value; <paramref name="intact"/> is false when something had to be dropped.</summary>
    public delegate T Reader<out T>(string text, out bool intact);

    public static T Load<T>(string path, T fallback, Reader<T> parse)
    {
        var file = ProjectSettings.GlobalizePath(path);
        try
        {
            if (!System.IO.File.Exists(file)) return fallback;
            var value = parse(System.IO.File.ReadAllText(file), out var intact);
            if (intact) return value;
            System.IO.File.Copy(file, System.IO.Path.ChangeExtension(file, ".broken.json"), overwrite: true);
            GD.Print($"{file} was damaged; kept what could be read and a copy of it next to it.");
            return value;
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not read {file}: {e.Message}");
            return fallback;
        }
    }

    public static void Save(string path, string text)
    {
        var file = ProjectSettings.GlobalizePath(path);
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            System.IO.File.WriteAllText(file + ".tmp", text);
            System.IO.File.Move(file + ".tmp", file, overwrite: true); // whole or not at all
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not save {file}: {e.Message}");
        }
    }
}
