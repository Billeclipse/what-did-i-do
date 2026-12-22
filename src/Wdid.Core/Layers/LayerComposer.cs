using Wdid.Core.Config;

namespace Wdid.Core.Layers;

/// <summary>
/// Turns the loaded data plus a layer number — and the verdict the layer above ended with — into the config that layer
/// is actually played with: balance values scaled, norm weights scaled, the layer's extra watchers added to the level.
/// Systems therefore never ask "which layer is this?" — they read the same config keys as always. A layer without
/// modifiers returns the loaded config itself, so the first layer is the base balance bit for bit.
/// </summary>
public static class LayerComposer
{
    /// <summary>Number of layers (1 when the data has no <c>layers.json</c>).</summary>
    public static int Count(GameConfig config) => config.Layers?.Layers.Count ?? 1;

    /// <summary>The layer with this 1-based number, or null for data without layers.</summary>
    public static LayerConfig? Layer(GameConfig config, int number) =>
        config.Layers is { Layers.Count: > 0 } layers ? layers.Layers[Math.Clamp(number, 1, layers.Layers.Count) - 1] : null;

    /// <summary>
    /// What a verdict of tier <paramref name="carry"/> on the layer above does to layer <paramref name="number"/>, or
    /// null when it does nothing: no such tier in <c>verdictCarry</c>, no verdict, or the first layer (nothing is above it).
    /// </summary>
    public static VerdictCarryConfig? CarryOf(GameConfig config, int number, string? carry) =>
        carry is not null && number > 1 && config.Layers is { } layers && layers.VerdictCarry.TryGetValue(carry, out var c) ? c : null;

    /// <summary>The config layer <paramref name="number"/> (1-based) is played with after a verdict of tier <paramref name="carry"/> above it.</summary>
    public static GameConfig Compose(GameConfig loaded, int number, string? carry = null)
    {
        loaded = loaded.ComposedFrom ?? loaded; // never stack one layer's modifiers on another's
        if (Layer(loaded, number) is not { } layer) return loaded;
        var verdict = CarryOf(loaded, number, carry);
        if (IsNeutral(layer) && verdict is null) return loaded;

        var b = loaded.Balance;
        var balance = b with
        {
            Npc = b.Npc with { ChaseSpeed = layer.ChaseSpeed ?? b.Npc.ChaseSpeed },
            Suspicion = b.Suspicion with
            {
                Gain = b.Suspicion.Gain * layer.SuspicionGainScale * (verdict?.SuspicionGainScale ?? 1f),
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
            Level = loaded.Level with
            {
                Npcs = loaded.Level.Npcs.Select(n => layer.ChangedNpcs.FirstOrDefault(c => c.Id == n.Id) ?? n)
                    .Concat(Watchers(layer, verdict?.Watchers ?? 0)).ToList(),
                Props = loaded.Level.Props.Select(p => layer.BendProof.Contains(p.Id) ? p with { ResistsBend = true, BendUnlocks = false } : p).ToList(),
            },
            Roles = ComposeRoles(loaded.Roles, layer.Roles),
        };
    }

    /// <summary>The roles as this layer plays them: its duty times, real-staff multiplier and uniform spots replace the base ones.</summary>
    public static RolesConfig? ComposeRoles(RolesConfig? roles, LayerRolesConfig? layer)
    {
        if (roles is null || layer is null) return roles;
        return roles with
        {
            RealStaffGainMultiplier = layer.RealStaffGainMultiplier ?? roles.RealStaffGainMultiplier,
            Duty = roles.Duty is { } duty
                ? duty with { Seconds = layer.DutySeconds ?? duty.Seconds, CooldownSeconds = layer.DutyCooldownSeconds ?? duty.CooldownSeconds }
                : null,
            Roles = roles.Roles.Select(r => r with
            {
                UniformSpots = layer.UniformSpots.TryGetValue(r.Id, out var spots) ? spots : r.UniformSpots,
                RealStaff = layer.RealStaff.TryGetValue(r.Id, out var staff) ? r.RealStaff.Concat(staff).ToList() : r.RealStaff,
            }).ToList(),
        };
    }

    /// <summary>
    /// The layer's watchers after a verdict changed their number by <paramref name="delta"/>: fewer drops from the end of
    /// <c>extraWatchers</c>, more adds from the start of <c>reserveWatchers</c> (as far as either list goes).
    /// </summary>
    public static IEnumerable<NpcConfig> Watchers(LayerConfig layer, int delta) =>
        delta < 0 ? layer.ExtraWatchers.Take(Math.Max(0, layer.ExtraWatchers.Count + delta))
        : delta > 0 ? layer.ExtraWatchers.Concat(layer.ReserveWatchers.Take(delta))
        : layer.ExtraWatchers;

    /// <summary>True when the layer changes nothing in the simulation (its look may still differ).</summary>
    public static bool IsNeutral(LayerConfig l) =>
        l.NormWeightScale == 1f && l.SuspicionGainScale == 1f && l.SuspicionDecayScale == 1f && l.ShockRadiusScale == 1f &&
        l.AlarmRadiusScale == 1f && l.VisionRangeScale == 1f && l.VisionAngleScale == 1f && l.TensionScale == 1f && l.ChaseSpeed is null &&
        l.ExtraWatchers.Count == 0 && l.ReserveWatchers.Count == 0 && l.ChangedNpcs.Count == 0 && l.BendProof.Count == 0 && l.Roles is null;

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
