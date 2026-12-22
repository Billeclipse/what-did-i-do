namespace Wdid.Core.Hints;

/// <summary>The reasons for a loss the dream can hint at (keys of <c>hints.json</c>).</summary>
public static class HintCauses
{
    public const string NeverHid = "never_hid";
    public const string OutOfBreath = "out_of_breath";
    public const string BentInHearing = "bent_in_hearing";
    public const string NeverUniform = "never_uniform";
    public const string IgnoredBell = "ignored_bell";
    public const string SeenChanging = "seen_changing";

    public static IReadOnlyList<string> All { get; } = new[] { NeverHid, OutOfBreath, BentInHearing, NeverUniform, IgnoredBell, SeenChanging };
}
