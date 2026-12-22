using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Names the recordings of real play and keeps them from filling a player's disk. A run saved by itself is <c>run-*.json</c>
/// and only the newest are kept; one the player asked for (F9) is <c>kept-*.json</c> and stays until they delete it.
/// </summary>
public static class RecordingsFolder
{
    public const string Path = "user://recordings";

    /// <summary>How many automatic recordings a released game keeps. The editor and debug builds keep them all: they are playtests.</summary>
    public const int Newest = 20;

    public static string FileFor(string startedAt, bool kept) => $"{Path}/{(kept ? "kept" : "run")}-{startedAt.Replace(':', '-').Replace('T', '_')}.json";

    /// <summary>Deletes the oldest automatic recordings in <paramref name="folder"/> beyond <paramref name="count"/>; the names hold the time, so they sort by age.</summary>
    public static void KeepNewest(string folder, int count)
    {
        try
        {
            foreach (var old in System.IO.Directory.GetFiles(folder, "run-*.json").OrderByDescending(f => f, StringComparer.Ordinal).Skip(count))
                System.IO.File.Delete(old);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Could not tidy up {folder}: {e.Message}");
        }
    }
}
