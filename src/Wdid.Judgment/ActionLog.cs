namespace Wdid.Judgment;

/// <summary>
/// Append-only history of <see cref="ActionRecord"/>s in tick order.
/// It is the single memory that judges read, both live (per action) and after a session (summaries, verdicts).
/// </summary>
public sealed class ActionLog
{
    private readonly List<ActionRecord> _records;

    /// <summary>Creates an empty log.</summary>
    public ActionLog() => _records = new List<ActionRecord>();

    /// <summary>Re-creates a log from previously saved records (must be in non-decreasing tick order).</summary>
    [System.Text.Json.Serialization.JsonConstructor]
    public ActionLog(IReadOnlyList<ActionRecord> records)
    {
        _records = new List<ActionRecord>();
        foreach (var r in records) Append(r);
    }

    /// <summary>All records, oldest first. Exposed read-only for serialization and iteration.</summary>
    public IReadOnlyList<ActionRecord> Records => _records;

    /// <summary>Number of records.</summary>
    public int Count => _records.Count;

    /// <summary>Appends a record. Ticks must never go backwards: the log is history, not a scratchpad.</summary>
    public void Append(ActionRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (_records.Count > 0 && record.Tick < _records[^1].Tick)
            throw new ArgumentException($"Tick {record.Tick} is older than the last record ({_records[^1].Tick}).", nameof(record));
        _records.Add(record);
    }

    /// <summary>Returns matching records, oldest first. Tick windows use binary search, so windowed queries stay cheap.</summary>
    public IReadOnlyList<ActionRecord> Query(ActionQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var start = query.FromTick is { } from ? LowerBound(from) : 0;
        var result = new List<ActionRecord>();
        for (var i = start; i < _records.Count; i++)
        {
            var r = _records[i];
            if (query.ToTick is { } to && r.Tick > to) break;
            if (query.Matches(r)) result.Add(r);
        }

        return result;
    }

    /// <summary>Records in the inclusive tick window [<paramref name="fromTick"/>, <paramref name="toTick"/>].</summary>
    public IReadOnlyList<ActionRecord> Window(long fromTick, long toTick) =>
        Query(new ActionQuery { FromTick = fromTick, ToTick = toTick });

    /// <summary>Records by one actor.</summary>
    public IReadOnlyList<ActionRecord> ByActor(string actorId) => Query(new ActionQuery { ActorId = actorId });

    /// <summary>Records carrying a tag.</summary>
    public IReadOnlyList<ActionRecord> ByTag(string tag) => Query(new ActionQuery { Tag = tag });

    private int LowerBound(long tick)
    {
        int lo = 0, hi = _records.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (_records[mid].Tick < tick) lo = mid + 1;
            else hi = mid;
        }

        return lo;
    }
}
