using System.Diagnostics;

namespace Wdid.Presentation;

/// <summary>Every sound of the game, made once when it starts. Knows nothing of Godot, so it can be made on other threads.</summary>
public sealed class SoundLibrary
{
    private SoundLibrary(SoundData[] effects, SoundData[] beds, double seconds) => (Effects, Beds, BuildSeconds) = (effects, beds, seconds);

    /// <summary>By <see cref="SoundId"/>.</summary>
    public IReadOnlyList<SoundData> Effects { get; }

    /// <summary>By <see cref="BedId"/>.</summary>
    public IReadOnlyList<SoundData> Beds { get; }

    /// <summary>How long making them took.</summary>
    public double BuildSeconds { get; }

    /// <param name="threads">-1 = as many as there are cores.</param>
    public static SoundLibrary Build(int threads = -1)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = threads };
        var clock = Stopwatch.StartNew();
        var effects = new SoundData[Enum.GetValues<SoundId>().Length];
        var beds = new SoundData[Enum.GetValues<BedId>().Length];
        var channels = new (float[] Buffer, float Loudness)[beds.Length * 2];
        // The long ones first, so that no core is left with one of them at the end.
        Parallel.For(0, channels.Length + effects.Length, options, i =>
        {
            if (i < channels.Length) channels[i] = BedRecipes.Channel((BedId)(i / 2), i % 2);
            else effects[i - channels.Length] = SoundRecipes.Make((SoundId)(i - channels.Length));
        });
        Parallel.For(0, beds.Length, options, i => beds[i] = SoundData.Loop(channels[i * 2].Buffer, channels[(i * 2) + 1].Buffer, channels[i * 2].Loudness));
        return new SoundLibrary(effects, beds, clock.Elapsed.TotalSeconds);
    }
}
