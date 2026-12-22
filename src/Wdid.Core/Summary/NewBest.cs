namespace Wdid.Core.Summary;

/// <summary>Which of the two bests a result has just beaten. A first result beats nothing: it is only <see cref="First"/>.</summary>
public readonly record struct NewBest(bool Time, bool Verdict, bool First = false)
{
    /// <summary>An older result was beaten.</summary>
    public bool Any => Time || Verdict;
}
