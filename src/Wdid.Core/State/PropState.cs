namespace Wdid.Core.State;

/// <summary>Dynamic data of a prop (bent by the dream, already used…).</summary>
public sealed class PropState
{
    public required string Id { get; set; }
    public bool Bent { get; set; }
    public int TimesUsed { get; set; }
    public bool Unlocked { get; set; }
}
