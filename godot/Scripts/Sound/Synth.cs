namespace Wdid.Presentation;

/// <summary>
/// The few instruments every sound is made of: struck wood, soft tones, filtered air and a small room. Writes into a mono
/// buffer. With <see cref="Loops"/> whatever runs over the end goes on at the start, so a loop has no seam to hear.
/// </summary>
public sealed class Synth
{
    public const int Rate = 22050;
    private const float Tau = MathF.PI * 2f;
    private uint _noise;

    public Synth(float seconds, uint seed, bool loops = false)
    {
        Buffer = new float[(int)(seconds * Rate)];
        Loops = loops;
        _noise = (seed * 2654435761u) | 1u;
    }

    public float[] Buffer { get; }
    public bool Loops { get; }
    private float Seconds => (float)Buffer.Length / Rate;

    /// <summary>A tone struck at <paramref name="at"/> that dies away; <paramref name="bend"/> is how far its pitch has moved after one <paramref name="decay"/>.</summary>
    public Synth Tone(float at, float pitch, float level, float decay, float attack = 0.006f, float bend = 1f)
    {
        var start = (int)(at * Rate);
        var length = (int)(((decay * 6f) + attack) * Rate);
        if (!Loops) length = Math.Min(length, Buffer.Length - start);
        var fall = MathF.Exp(-1f / (decay * Rate));
        var rise = 1f / (attack * Rate);
        var (body, phase, step) = (1f, 0f, Tau * pitch / Rate);
        var (target, glide) = (step * bend, 1f - MathF.Exp(-1f / (decay * Rate)));
        for (var i = 0; i < length; i++)
        {
            var edge = Math.Min(1f, i * rise);
            Add(start + i, MathF.Sin(phase) * body * edge * level);
            phase += step;
            if (phase > Tau) phase -= Tau;
            if (bend != 1f) step += (target - step) * glide;
            if (edge >= 1f) body *= fall;
        }

        return this;
    }

    /// <summary>A soft mallet on a wooden bar: the tone and two quick overtones that make it wood and not a beep.</summary>
    public Synth Wood(float at, float pitch, float level, float decay) =>
        Tone(at, pitch, level, decay, 0.003f).Tone(at, pitch * 2.76f, level * 0.28f, decay * 0.3f, 0.002f).Tone(at, pitch * 5.4f, level * 0.08f, decay * 0.12f, 0.002f);

    /// <summary>Air, cloth, gravel: noise between two pitches that swells for <paramref name="rise"/> of its length and fades for the rest.</summary>
    public Synth Air(float at, float length, float level, float low, float high, float rise = 0.2f, float highEnd = 0f)
    {
        var start = (int)(at * Rate);
        var count = (int)(length * Rate);
        if (!Loops) count = Math.Min(count, Buffer.Length - start);
        var (a, b, c) = (0f, 0f, 0f);
        var cut = Pole(low);
        var (from, to) = (Pole(high), Pole(highEnd > 0 ? highEnd : high));
        for (var i = 0; i < count; i++)
        {
            var t = i / (length * Rate);
            var k = from + ((to - from) * t);
            a += (Noise() - a) * k;
            b += (a - b) * k;
            c += (b - c) * cut;
            var shape = t < rise ? t / rise : (1f - t) / (1f - rise);
            Add(start + i, (b - c) * shape * shape * level);
        }

        return this;
    }

    /// <summary>A held tone for loops, swelling <paramref name="swells"/> times per round; both are rounded to fit the loop.</summary>
    public Synth Hold(float pitch, float level, int swells = 0, float depth = 0.5f, float phase = 0f)
    {
        var step = Tau * MathF.Max(1f, MathF.Round(pitch * Seconds)) / Buffer.Length;
        var slow = Tau * swells / Buffer.Length;
        for (var i = 0; i < Buffer.Length; i++)
        {
            var swell = swells == 0 ? 1f : 1f - (depth * (0.5f + (0.5f * MathF.Sin((slow * i) + phase))));
            Buffer[i] += MathF.Sin((float)(((double)step * i) % Tau) + phase) * level * swell;
        }

        return this;
    }

    /// <summary>Held air for loops between two pitches, its level given by <paramref name="shape"/> (0..1 round the loop → level).</summary>
    public Synth Wind(float low, float high, Func<float, float> shape)
    {
        var noise = new float[Buffer.Length];
        for (var i = 0; i < noise.Length; i++) noise[i] = Noise();
        var (a, b, c, d) = (0f, 0f, 0f, 0f);
        var (cut, top) = (Pole(low), Pole(high));
        var level = 0f;
        // Starts a second before the loop does, on the loop's own end: the filters then stand as they will at the end, so the seam closes.
        for (var i = -Math.Min(noise.Length, Rate); i < noise.Length; i++)
        {
            a += (noise[i < 0 ? i + noise.Length : i] - a) * top;
            b += (a - b) * top;
            c += (b - c) * cut;
            d += (b - c - d) * cut;
            if (i < 0) continue;
            if (i % 32 == 0) level = shape((float)i / noise.Length);
            Buffer[i] += (b - c - d) * level;
        }

        return this;
    }

    /// <summary>Takes the edge off everything so far.</summary>
    public Synth Muffle(float above)
    {
        var k = Pole(above);
        var (a, b) = (0f, 0f);
        var dulled = new float[Buffer.Length];
        for (var i = Loops ? -Math.Min(Buffer.Length, Rate / 2) : 0; i < Buffer.Length; i++)
        {
            a += (Buffer[i < 0 ? i + Buffer.Length : i] - a) * k;
            b += (a - b) * k;
            if (i >= 0) dulled[i] = b;
        }

        dulled.CopyTo(Buffer, 0);
        return this;
    }

    /// <summary>A small dream of a room: the sound comes back a few times, duller each time.</summary>
    public Synth Room(float amount, float tail = 0.6f)
    {
        var wet = new float[Buffer.Length];
        foreach (var delay in new[] { 1117, 1423, 1777, 2131 })
        {
            var line = new float[delay];
            var dull = 0f;
            for (int i = 0, at = 0; i < Buffer.Length; i++)
            {
                var back = line[at];
                dull += (back - dull) * 0.35f;
                line[at] = Buffer[i] + (dull * tail);
                wet[i] += back;
                if (++at == delay) at = 0;
            }
        }

        for (var i = 0; i < Buffer.Length; i++) Buffer[i] += wet[i] * amount * 0.5f;
        return this;
    }

    private static float Pole(float pitch) => 1f - MathF.Exp(-Tau * pitch / Rate);

    private void Add(int at, float value)
    {
        if (at < Buffer.Length) Buffer[at] += value;
        else if (Loops) Buffer[at % Buffer.Length] += value;
    }

    /// <summary>White noise, -1..1: always the same for the same seed, and never the simulation's.</summary>
    public float Noise()
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return (_noise * (2f / uint.MaxValue)) - 1f;
    }
}
