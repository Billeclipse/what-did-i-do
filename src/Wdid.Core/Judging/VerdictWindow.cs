namespace Wdid.Core.Judging;

/// <summary>The context a verdict is judged in: which stretch of the log (a stay in a layer) is being looked at.</summary>
public sealed record VerdictWindow(long FromTick, long ToTick);
