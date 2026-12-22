namespace Wdid.Presentation.Tests;

/// <summary>
/// Measures a finished sound as it will be played, because whoever builds it may not be able to hear it: length, peak,
/// loudness, offset, the strongest pitches, how much of it is above 4 kHz, and how rough its seam or its ends are.
/// </summary>
public sealed record SoundMeter(string Name, bool Loops, double Seconds, float Peak, float Loudness, float Offset, float Seam, float High, IReadOnlyList<int> Pitches)
{
    private const int Window = 8192;

    public static SoundMeter Of(string name, SoundData sound)
    {
        var channels = new float[sound.Channels][];
        var length = sound.Pcm.Length / 2 / sound.Channels;
        for (var c = 0; c < channels.Length; c++)
        {
            channels[c] = new float[length];
            for (var i = 0; i < length; i++) channels[c][i] = BitConverter.ToInt16(sound.Pcm, ((i * sound.Channels) + c) * 2) / 32768f;
        }

        var spectrum = Spectrum(channels[0]);
        var (all, high) = (1e-12, 0.0);
        for (var i = 1; i < spectrum.Length; i++)
        {
            all += spectrum[i];
            if (i * (double)Synth.Rate / Window > 4000) high += spectrum[i];
        }

        return new SoundMeter(name, sound.Loops, (double)length / Synth.Rate, channels.Max(c => c.Max(MathF.Abs)), SoundData.Loudness(channels), channels.Max(c => MathF.Abs(c.Average())),
            channels.Max(c => sound.Loops ? SeamOf(c) : MathF.Max(MathF.Abs(c[0]), MathF.Abs(c[^1]))), (float)(high / all), Strongest(spectrum));
    }

    /// <summary>What is wrong with it (empty: nothing).</summary>
    public IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (Peak >= 0.98f) faults.Add($"clips (peak {Peak:0.00})");
        if (Offset > 0.002f) faults.Add($"has a DC offset of {Offset:0.0000}");
        if (Loudness < -45f || Peak < 0.005f) faults.Add($"is silent ({Loudness:0.0} dB)");
        if (Loops && Seam > 1.5f) faults.Add($"jumps at the loop point ({Seam:0.0}x its steepest step)");
        if (!Loops && Seam > 0.002f) faults.Add($"clicks at an end ({Seam:0.0000})");
        if (High > 0.05f) faults.Add($"is shrill ({High:P0} above 4 kHz)");
        return faults;
    }

    /// <summary>The step from the last sample to the first, and how sharply it turns there, against the steepest anywhere else in the loop.</summary>
    private static float SeamOf(float[] x)
    {
        var (step, turn) = (1e-6f, 1e-6f);
        for (var i = 2; i < x.Length; i++)
        {
            step = MathF.Max(step, MathF.Abs(x[i] - x[i - 1]));
            turn = MathF.Max(turn, MathF.Abs(x[i] - (2 * x[i - 1]) + x[i - 2]));
        }

        var turnAt = MathF.Max(MathF.Abs(x[0] - (2 * x[^1]) + x[^2]), MathF.Abs(x[1] - (2 * x[0]) + x[^1]));
        return MathF.Max(MathF.Abs(x[0] - x[^1]) / step, turnAt / turn);
    }

    private static double[] Spectrum(float[] x)
    {
        var sum = new double[Window / 2];
        for (var from = 0; from == 0 || from + Window <= x.Length; from += Window / 2)
        {
            var (re, im) = (new double[Window], new double[Window]);
            var count = Math.Min(Window, x.Length - from);
            for (var i = 0; i < count; i++) re[i] = x[from + i] * (0.5 - (0.5 * Math.Cos(2 * Math.PI * i / count)));
            Fft(re, im);
            for (var i = 0; i < sum.Length; i++) sum[i] += (re[i] * re[i]) + (im[i] * im[i]);
        }

        return sum;
    }

    /// <summary>The three strongest pitches that are not neighbours of a stronger one.</summary>
    private static IReadOnlyList<int> Strongest(double[] spectrum)
    {
        var found = new List<int>();
        var order = Enumerable.Range(5, spectrum.Length - 5).OrderByDescending(i => spectrum[i]).ToList();
        foreach (var bin in order)
        {
            var pitch = (int)Math.Round(bin * (double)Synth.Rate / Window);
            if (found.TrueForAll(f => Math.Abs(f - pitch) > Math.Max(10, 0.12 * f))) found.Add(pitch);
            if (found.Count == 3 || spectrum[bin] < spectrum[order[0]] * 0.001) break;
        }

        return found;
    }

    private static void Fft(double[] re, double[] im)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (re[i], re[j], im[i], im[j]) = (re[j], re[i], im[j], im[i]);
        }

        for (var size = 2; size <= n; size <<= 1)
        {
            var angle = -2 * Math.PI / size;
            for (var from = 0; from < n; from += size)
            for (var k = 0; k < size / 2; k++)
            {
                var (cos, sin) = (Math.Cos(angle * k), Math.Sin(angle * k));
                var (a, b) = (from + k, from + k + (size / 2));
                var (x, y) = ((re[b] * cos) - (im[b] * sin), (re[b] * sin) + (im[b] * cos));
                (re[b], im[b], re[a], im[a]) = (re[a] - x, im[a] - y, re[a] + x, im[a] + y);
            }
        }
    }
}
