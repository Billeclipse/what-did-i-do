namespace Wdid.Presentation;

/// <summary>
/// One music file: it begins at <paramref name="Start"/> (seconds), the beat on which the drums and the melody come in after a
/// quiet opening. At its end it goes on at <paramref name="LoopStart"/> (seconds; the end already holds the start, with the
/// old ending ringing out over it). <paramref name="Gain"/> (dB) brings it under the effects; <c>SoundCheck</c> measures that.
/// </summary>
public sealed record Song(string Path, double Start, double LoopStart, float Gain)
{
    /// <summary>Seconds per beat. Every song file starts on a beat; the chase has two in each.</summary>
    public const double Beat = 60.0 / 84;

    /// <summary>By <see cref="SongId"/>.</summary>
    public static IReadOnlyList<Song> All { get; } = new Song[]
    {
        new("res://assets/music/music-cafe.ogg", 22.857143, 5.714292, -9f),
        new("res://assets/music/music-night.ogg", 22.857143, 5.714292, -9f),
        new("res://assets/music/music-deep.ogg", 22.857143, 5.714292, -9f),
        new("res://assets/music/music-chase.ogg", 11.428571, 14.285708, -6f),
    };
}
