using Wdid.Core.Config;

namespace Wdid.Core.Recording;

/// <summary>
/// Finds the data a recording was made with, which a loose replay needs as its reference (<see cref="ReplayDivergence"/>).
/// Balance moves on after a playtest, so the built-in data stops matching; each playtest folder therefore keeps a snapshot
/// of its data in a <c>data</c> subfolder next to the recordings.
/// </summary>
public static class RecordedData
{
    /// <summary>Name of the snapshot folder next to a recording.</summary>
    public const string FolderName = "data";

    /// <summary>
    /// The built-in data if the recording was made with it, else the snapshot next to the recording if its version matches,
    /// else null (no reference: the replay can still run, but nobody can say where it stops meaning what the player did).
    /// </summary>
    public static GameConfig? Find(string recordingPath, RunRecording recording, GameConfig builtIn)
    {
        if (builtIn.DataVersion == recording.DataVersion) return builtIn;
        var folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(recordingPath)) ?? ".", FolderName);
        if (!File.Exists(Path.Combine(folder, GameDataLoader.BalanceFile))) return null;
        var snapshot = GameDataLoader.LoadFromDirectory(folder);
        return snapshot.DataVersion == recording.DataVersion ? snapshot : null;
    }
}
