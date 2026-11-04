namespace Wdid.Core.Config;

/// <summary>The dream's idea of "normal": a list of norms, each judging certain player actions.</summary>
public sealed record NormsConfig
{
    public required IReadOnlyList<NormConfig> Norms { get; init; }
}
