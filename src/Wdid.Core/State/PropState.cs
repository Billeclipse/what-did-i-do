namespace Wdid.Core.State;

/// <summary>Dynamic data of a prop (bent by the dream, already used…).</summary>
public sealed class PropState
{
    public required string Id { get; set; }
    public bool Bent { get; set; }
    public int TimesUsed { get; set; }
    public bool Unlocked { get; set; }

    /// <summary>A detached copy (for the step-start snapshot a collapse rewinds to).</summary>
    public PropState Copy() => new() { Id = Id, Bent = Bent, TimesUsed = TimesUsed, Unlocked = Unlocked };
}
