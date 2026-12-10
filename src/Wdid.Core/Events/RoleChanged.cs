namespace Wdid.Core.Events;

/// <summary>
/// The player finished putting on a uniform (<paramref name="RoleId"/>) or taking one off (<paramref name="RoleId"/> null,
/// <paramref name="PreviousRoleId"/> the role taken off). <paramref name="Witnesses"/> saw it and know the disguise now.
/// </summary>
public sealed record RoleChanged(long Tick, string? RoleId, string? PreviousRoleId, IReadOnlyList<string> Witnesses) : IWorldEvent;
