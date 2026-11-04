namespace Wdid.Core.Randomness;

/// <summary>
/// The only source of randomness in the simulation. Injected per run and seeded, so the same seed and
/// the same commands always produce the same world. Its state is exposed so it can be saved with the world.
/// </summary>
public interface IRandom
{
    /// <summary>Internal generator state (save it to resume the exact same sequence).</summary>
    ulong State { get; }

    /// <summary>Restores a state previously read from <see cref="State"/>.</summary>
    void Restore(ulong state);

    /// <summary>Uniform double in [0, 1).</summary>
    double NextDouble();

    /// <summary>Uniform int in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    int NextInt(int minInclusive, int maxExclusive);

    /// <summary>True with probability <paramref name="probability"/>.</summary>
    bool Chance(double probability);
}
