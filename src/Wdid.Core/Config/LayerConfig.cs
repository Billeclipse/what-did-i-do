namespace Wdid.Core.Config;

/// <summary>
/// One layer of the dream: the same level and mission, played under modifiers on the base balance. Deeper layers judge
/// harder, forgive slower, see further and hold more watchers — a layer never needs its own map or mission.
/// All scales multiply the base value (1 = unchanged).
/// </summary>
public sealed record LayerConfig
{
    public required string Id { get; init; }

    /// <summary>Shown in the HUD, e.g. "The dream beneath".</summary>
    public required string Name { get; init; }

    /// <summary>Multiplies every norm weight of every mission step: how strange the same act is down here.</summary>
    public required float NormWeightScale { get; init; }

    /// <summary>Multiplies <c>suspicion.gain</c>.</summary>
    public required float SuspicionGainScale { get; init; }

    /// <summary>Multiplies <c>suspicion.decayPerSecond</c> (below 1 = the town forgets more slowly).</summary>
    public required float SuspicionDecayScale { get; init; }

    /// <summary>
    /// Multiplies the distance from which a heavy act still shocks its witness (applied to <c>suspicion.shockMinStrength</c>
    /// through the vision falloff, so 1.25 turns "within 80 % of the vision range" into "anywhere in sight").
    /// </summary>
    public required float ShockRadiusScale { get; init; }

    /// <summary>Multiplies <c>suspicion.alertRadius</c>: how far a shocked witness's alarm carries.</summary>
    public required float AlarmRadiusScale { get; init; }

    /// <summary>Multiplies <c>perception.visionRange</c>.</summary>
    public required float VisionRangeScale { get; init; }

    /// <summary>Multiplies <c>perception.visionHalfAngleDegrees</c>.</summary>
    public required float VisionAngleScale { get; init; }

    /// <summary>
    /// Multiplies everything that feeds Dream Tension (suspicion weights, hostile bonus, attack pressure), so the same
    /// trouble brings the collapse sooner.
    /// </summary>
    public required float TensionScale { get; init; }

    /// <summary>Replaces <c>npc.chaseSpeed</c> (null = keep it). Like the base value it must lie between walking and running.</summary>
    public float? ChaseSpeed { get; init; }

    /// <summary>0..1: how strange the world looks before any tension (wobble, vignette). Presentation only.</summary>
    public required float Distortion { get; init; }

    /// <summary>−0.5..0.5 turns of hue rotation applied to the whole picture. Presentation only.</summary>
    public required float PaletteShift { get; init; }

    /// <summary>
    /// The collapse with this number (counted within one stay in the layer) throws the player out, up one layer, where the
    /// mission starts again; earlier collapses rewind the step as usual. In the first layer, which has nothing above it, the
    /// layer itself starts over. 0 = never.
    /// </summary>
    public required int CollapsesToKick { get; init; }

    /// <summary>Projections that only exist in this layer: full NPC entries (position, routine, alertness) added to the level's.</summary>
    public IReadOnlyList<NpcConfig> ExtraWatchers { get; init; } = Array.Empty<NpcConfig>();

    /// <summary>
    /// Watchers held back for a bad verdict on the layer above (<c>verdictCarry.*.watchers</c> &gt; 0 adds them in this
    /// order). A clean verdict instead drops watchers from the end of <see cref="ExtraWatchers"/>.
    /// </summary>
    public IReadOnlyList<NpcConfig> ReserveWatchers { get; init; } = Array.Empty<NpcConfig>();

    /// <summary>Level NPCs that live differently in this layer: each entry replaces the level's NPC with the same id.</summary>
    public IReadOnlyList<NpcConfig> ChangedNpcs { get; init; } = Array.Empty<NpcConfig>();

    /// <summary>Props (ids) the dream ability cannot bend in this layer, so what they lock needs its key.</summary>
    public IReadOnlyList<string> BendProof { get; init; } = Array.Empty<string>();

    /// <summary>Duty times, real-staff multiplier and uniform spots in this layer, or null to keep <c>roles.json</c>'s.</summary>
    public LayerRolesConfig? Roles { get; init; }
}
