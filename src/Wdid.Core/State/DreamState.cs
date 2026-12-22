using System.Text.Json.Serialization;

namespace Wdid.Core.State;

/// <summary>Global dream state: tension, attack pressure, and counters used by the level summary.</summary>
public sealed class DreamState
{
    /// <summary>0..100. Drives distortion in the presentation; collapse at the configured maximum.</summary>
    public float Tension { get; set; }
    public float AttackPressure { get; set; }

    /// <summary>True during a hostile episode: from the first Projection turning hostile until none is hostile or searching.</summary>
    public bool IsHostile { get; set; }
    public int HostileEpisodes { get; set; }
    public int Collapses { get; set; }

    /// <summary>Seconds of darkness left after a collapse (the town stands still). Left out of saves while 0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float BlackoutRemaining { get; set; }

    /// <summary>What the dream says in that darkness, or null. Left out of saves when null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Hint { get; set; }

    /// <summary>What turned the dream before that collapse, in plain words, or null. Left out of saves when null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LossReason { get; set; }
}
