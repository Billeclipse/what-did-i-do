namespace Wdid.Presentation;

/// <summary>One finished sound as 16-bit samples: centred, brought to its loudness, never near clipping.</summary>
public sealed record SoundData(byte[] Pcm, int Channels, bool Loops)
{
    /// <summary>No sample is ever louder than this (-1.4 dB).</summary>
    public const float Ceiling = 0.85f;
    private const int LoudWindow = Synth.Rate / 10;

    /// <summary>An effect: starts and ends in silence.</summary>
    public static SoundData OneShot(float[] sound, float loudness)
    {
        Centre(sound, loops: false);
        var (rise, fall) = (Synth.Rate / 1000, Math.Min(sound.Length / 3, Synth.Rate / 12));
        for (var i = 0; i < rise; i++) sound[i] *= (float)i / rise;
        for (var i = 0; i < fall; i++) sound[^(i + 1)] *= (float)i / fall;
        return new SoundData(Encode(Gain(loudness, sound), sound), 1, false);
    }

    /// <summary>A loop with two channels, both turned up by the same amount.</summary>
    public static SoundData Loop(float[] left, float[] right, float loudness)
    {
        Centre(left, loops: true);
        Centre(right, loops: true);
        return new SoundData(Encode(Gain(loudness, left, right), left, right), 2, true);
    }

    /// <summary>
    /// How loud a sound seems, in dB: the loudest tenth of a second, with what lies below 200 Hz counting less, as it
    /// does for an ear.
    /// </summary>
    public static float Loudness(params float[][] channels)
    {
        var loudest = 0f;
        foreach (var sound in channels)
        {
            var (low, sum, k) = (0f, 0f, 1f - MathF.Exp(-2f * MathF.PI * 200f / Synth.Rate));
            var count = 0;
            foreach (var x in sound)
            {
                low += (x - low) * k;
                sum += (x - low) * (x - low);
                if (++count < LoudWindow) continue;
                loudest = MathF.Max(loudest, sum / LoudWindow);
                (sum, count) = (0f, 0);
            }

            loudest = MathF.Max(loudest, sum / LoudWindow);
        }

        return 10f * MathF.Log10(loudest + 1e-12f);
    }

    /// <summary>Takes out what is not sound: an offset, and in an effect everything too slow to hear.</summary>
    private static void Centre(float[] sound, bool loops)
    {
        if (!loops)
        {
            var (slow, k) = (0f, 1f - MathF.Exp(-2f * MathF.PI * 25f / Synth.Rate));
            for (var i = 0; i < sound.Length; i++)
            {
                slow += (sound[i] - slow) * k;
                sound[i] -= slow;
            }
        }

        var mean = 0.0;
        foreach (var x in sound) mean += x;
        var offset = (float)(mean / sound.Length);
        for (var i = 0; i < sound.Length; i++) sound[i] -= offset;
    }

    private static float Gain(float loudness, params float[][] channels)
    {
        var peak = 1e-6f;
        foreach (var sound in channels)
            foreach (var x in sound) peak = MathF.Max(peak, MathF.Abs(x));
        return MathF.Min(MathF.Pow(10f, (loudness - Loudness(channels)) / 20f), Ceiling / peak);
    }

    private static byte[] Encode(float gain, params float[][] channels)
    {
        var pcm = new byte[channels[0].Length * channels.Length * 2];
        for (var c = 0; c < channels.Length; c++)
        for (var i = 0; i < channels[c].Length; i++)
        {
            var value = (short)MathF.Round(channels[c][i] * gain * short.MaxValue);
            var at = ((i * channels.Length) + c) * 2;
            pcm[at] = (byte)value;
            pcm[at + 1] = (byte)(value >> 8);
        }

        return pcm;
    }
}
