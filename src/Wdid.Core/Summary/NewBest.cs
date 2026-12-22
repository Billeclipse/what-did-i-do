namespace Wdid.Core.Summary;

/// <summary>Which of the two bests a result has just beaten (a first result beats nothing and counts as both).</summary>
public readonly record struct NewBest(bool Time, bool Verdict)
{
    public bool Any => Time || Verdict;
}
