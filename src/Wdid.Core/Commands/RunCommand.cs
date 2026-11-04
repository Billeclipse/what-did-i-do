namespace Wdid.Core.Commands;

/// <summary>Hold or release the run key.</summary>
public sealed record RunCommand(bool Running) : ICommand;
