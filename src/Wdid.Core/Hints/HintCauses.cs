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
    public const string NoTicket = "no_ticket";
    public const string CutQueue = "cut_queue";
    public const string WrongUniform = "wrong_uniform";

    /// <summary>Did something strange in plain view: true of every loss, so no loss goes without a hint.</summary>
    public const string Watched = "watched";

    /// <summary>The causes of hint data that has no <see cref="Watched"/> (playtest 4's), where a loss may stay silent.</summary>
    public static IReadOnlyList<string> BeforeEveryLossHadAHint { get; } = new[] { NeverHid, OutOfBreath, BentInHearing, NeverUniform, IgnoredBell, SeenChanging };

    public static IReadOnlyList<string> All { get; } = BeforeEveryLossHadAHint.Concat(new[] { NoTicket, CutQueue, WrongUniform, Watched }).ToArray();
}
