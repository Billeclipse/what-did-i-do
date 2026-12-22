namespace Wdid.Judgment;

/// <summary>
/// Where an action happened, in whatever 2D units the host game uses.
/// Kept as its own tiny type so the module never depends on a game's vector type.
/// </summary>
public readonly record struct ActionPosition(float X, float Y);
