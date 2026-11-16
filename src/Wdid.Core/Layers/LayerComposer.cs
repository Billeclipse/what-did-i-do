using Wdid.Core.Config;

namespace Wdid.Core.Layers;

/// <summary>
/// Turns the loaded data plus a layer number into the config that layer is actually played with: balance values scaled,
/// norm weights scaled, the layer's extra watchers added to the level. Systems therefore never ask "which layer is this?" —
/// they read the same config keys as always. A layer without modifiers returns the loaded config itself, so the first
/// layer is the base balance bit for bit.
/// </summary>
public static class LayerComposer
{
    /// <summary>Number of layers (1 when the data has no <c>layers.json</c>).</summary>
    public static int Count(GameConfig config) => config.Layers?.Layers.Count ?? 1;

    /// <summary>The layer with this 1-based number, or null for data without layers.</summary>
    public static LayerConfig? Layer(GameConfig config, int number) =>
        config.Layers is { Layers.Count: > 0 } layers ? layers.Layers[Math.Clamp(number, 1, layers.Layers.Count) - 1] : null;

    /// <summary>The config layer <paramref name="number"/> (1-based) is played with.</summary>
    public static GameConfig Compose(GameConfig loaded, int number)
    {
        loaded = loaded.ComposedFrom ?? loaded; // never stack one layer's modifiers on another's
        if (Layer(loaded, number) is not { } layer || IsNeutral(layer)) return loaded;
        var b = loaded.Balance;
        var balance = b with
        {
            Suspicion = b.Suspicion with
            {
                Gain = b.Suspicion.Gain * layer.SuspicionGainScale,
                DecayPerSecond = b.Suspicion.DecayPerSecond * layer.SuspicionDecayScale,
                ShockMinStrength = ShockMinStrength(b, layer.ShockRadiusScale),
                AlertRadius = b.Suspicion.AlertRadius * layer.AlarmRadiusScale,
            },
            Perception = b.Perception with
            {
                VisionRange = b.Perception.VisionRange * layer.VisionRangeScale,
                VisionHalfAngleDegrees = b.Perception.VisionHalfAngleDegrees * layer.VisionAngleScale,
            },
            Tension = b.Tension with
            {
                AverageSuspicionWeight = b.Tension.AverageSuspicionWeight * layer.TensionScale,
                MaxSuspicionWeight = b.Tension.MaxSuspicionWeight * layer.TensionScale,
                HostileBonus = b.Tension.HostileBonus * layer.TensionScale,
                AttackPressure = b.Tension.AttackPressure * layer.TensionScale,
            },
        };
        return loaded with
        {
            ComposedFrom = loaded,
            Balance = balance,
            Mission = loaded.Mission with { Steps = loaded.Mission.Steps.Select(s => Scale(s, loaded.Norms, layer.NormWeightScale)).ToList() },
            Level = loaded.Level with { Npcs = loaded.Level.Npcs.Concat(layer.ExtraWatchers).ToList() },
        };
    }

    /// <summary>True when the layer changes nothing in the simulation (its look may still differ).</summary>
    public static bool IsNeutral(LayerConfig l) =>
        l.NormWeightScale == 1f && l.SuspicionGainScale == 1f && l.SuspicionDecayScale == 1f && l.ShockRadiusScale == 1f &&
        l.AlarmRadiusScale == 1f && l.VisionRangeScale == 1f && l.VisionAngleScale == 1f && l.TensionScale == 1f &&
        l.ExtraWatchers.Count == 0;

    /// <summary>
    /// The shock threshold for a shock radius scaled by <paramref name="scale"/>: perception strength falls linearly from
    /// <c>visionStrength</c>, so the distance at which it crosses the threshold scales with (visionStrength − threshold).
    /// </summary>
    public static float ShockMinStrength(BalanceConfig balance, float scale)
    {
        var s = balance.Suspicion;
        if (s.ShockSuspicion <= 0 || scale == 1f) return s.ShockMinStrength;
        var full = balance.Perception.VisionStrength;
        return full - ((full - s.ShockMinStrength) * scale);
    }

    private static MissionStepConfig Scale(MissionStepConfig step, NormsConfig norms, float scale)
    {
        if (scale == 1f) return step;
        var weights = new Dictionary<string, double>();
        foreach (var norm in norms.Norms)
            weights[norm.Id] = (step.NormWeights.TryGetValue(norm.Id, out var w) ? w : 1.0) * scale;
        return step with { NormWeights = weights };
    }
}
