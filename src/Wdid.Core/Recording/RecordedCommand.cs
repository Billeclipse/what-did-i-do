using Wdid.Core.Commands;

namespace Wdid.Core.Recording;

/// <summary>One command and the tick it was queued in (it took effect during that tick's <c>World.Tick()</c>).</summary>
public sealed record RecordedCommand(long Tick, ICommand Command);
