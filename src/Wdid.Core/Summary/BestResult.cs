namespace Wdid.Core.Summary;

/// <summary>The best time and, on its own, the mildest verdict (tier id) ever reached somewhere; the two need not come from one run.</summary>
public sealed record BestResult(double Seconds, string? Verdict);
