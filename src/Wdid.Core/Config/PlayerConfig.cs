namespace Wdid.Core.Config;

/// <summary>Player body, speeds and reach.</summary>
public sealed record PlayerConfig
{
    public required float Radius { get; init; }
    public required float WalkSpeed { get; init; }
    public required float RunSpeed { get; init; }
    public required float JumpSeconds { get; init; }
    public required float JumpDistance { get; init; }
    public required float InteractRange { get; init; }
    public required float BendRange { get; init; }
    public required float KnockbackSpeed { get; init; }
    public required float KnockbackSeconds { get; init; }
}
