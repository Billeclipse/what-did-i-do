namespace Wdid.Core.Summary;

/// <summary>One remembered anomaly for the summary ("the strangest thing you did").</summary>
public sealed record AnomalyHighlight(long Tick, string NormId, string Reason, double Score, int NoticedBy);
