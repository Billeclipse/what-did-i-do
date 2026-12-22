namespace Wdid.Core.Randomness;

/// <summary>
/// Small, fast, platform-independent PRNG (SplitMix64). Chosen over <see cref="System.Random"/> because its
/// algorithm and state are fully under our control, so sequences never change between .NET versions.
/// </summary>
public sealed class SplitMix64Random : IRandom
{
    private ulong _state;

    /// <summary>Creates a generator from a seed.</summary>
    public SplitMix64Random(ulong seed) => _state = seed;

    /// <inheritdoc />
    public ulong State => _state;

    /// <inheritdoc />
    public void Restore(ulong state) => _state = state;

    /// <summary>Next raw 64-bit value.</summary>
    public ulong NextULong()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <inheritdoc />
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <inheritdoc />
    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        var range = (ulong)((long)maxExclusive - minInclusive);
        return (int)((long)minInclusive + (long)(NextULong() % range));
    }

    /// <inheritdoc />
    public bool Chance(double probability) => probability > 0 && (probability >= 1 || NextDouble() < probability);
}
