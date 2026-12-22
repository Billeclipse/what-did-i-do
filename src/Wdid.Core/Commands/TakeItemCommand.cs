namespace Wdid.Core.Commands;

/// <summary>Pick up an item in reach (a specific one, or the nearest).</summary>
public sealed record TakeItemCommand(string? ItemId = null) : ICommand;
