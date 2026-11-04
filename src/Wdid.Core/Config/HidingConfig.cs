namespace Wdid.Core.Config;

/// <summary>Hiding rules.</summary>
public sealed record HidingConfig
{
    /// <summary>Max distance to a hiding spot to use it.</summary>
    public required float HideRange { get; init; }
}
