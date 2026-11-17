namespace Wdid.Core.Config;

/// <summary>One tier of the verdict scale as data: which scores it takes and the words shown for it.</summary>
public sealed record VerdictTierConfig
{
    public required string Id { get; init; }

    /// <summary>Scores below this land here; leave out on the last tier.</summary>
    public double? Below { get; init; }
    public required string Title { get; init; }
    public required string Text { get; init; }
}
