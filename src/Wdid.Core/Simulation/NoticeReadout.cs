using Wdid.Core.Events;
using Wdid.Core.State;

namespace Wdid.Core.Simulation;

/// <summary>
/// What a player should be able to <em>feel</em> about being noticed, kept up to date once per tick so every view shows
/// the same answer and none re-derives it per frame: how many Projections see the player right now (and the worst mood
/// among them), and the latest strange act that was noticed — when, by how many, whether it shocked a witness, and whom
/// the shocked witnesses alarmed. Watchers come from the world state; the pulse from the tick's own events
/// (<see cref="AnomalyNoticed"/>, <see cref="AlarmRaised"/>). It adds nothing to <see cref="WorldState"/>, so saves and
/// recordings are unchanged. Mission contacts never judge, so they never count.
/// </summary>
public sealed class NoticeReadout
{
    private readonly World _world;
    private readonly Dictionary<string, int> _index = new();
    private List<NpcState>? _npcs;
    private NpcState? _first;

    // The arrays below have one slot per person of the town, also for whoever is away on the train right now.
    private int[] _slotOf = Array.Empty<int>();
    private int[] _placeOf = Array.Empty<int>();
    private bool[] _contact = Array.Empty<bool>();
    private long[] _noticedTick = Array.Empty<long>();
    private long[] _shockedTick = Array.Empty<long>();
    private long[] _alarmedTick = Array.Empty<long>();
    private int[] _alarmedBy = Array.Empty<int>();
    private long _lastNoticeTick = long.MinValue / 2;
    private string? _lastNoticeAction;

    public NoticeReadout(World world)
    {
        _world = world;
        Rebuild();
        CountWatchers();
    }

    /// <summary>
    /// (Re)builds the per-Projection bookkeeping for the town as it is now. A layer change replaces the Projections, and
    /// whatever was being noticed belongs to the layer that is gone.
    /// </summary>
    private void Rebuild()
    {
        var world = _world;
        var npcs = world.State.Everyone.ToList();
        _index.Clear();
        PulseTick = -1;
        PulseWitnesses = 0;
        PulseShocked = false;
        AlarmTick = -1;
        _lastNoticeTick = long.MinValue / 2;
        _lastNoticeAction = null;
        _contact = new bool[npcs.Count];
        _noticedTick = new long[npcs.Count];
        _shockedTick = new long[npcs.Count];
        _alarmedTick = new long[npcs.Count];
        _alarmedBy = new int[npcs.Count];
        for (var i = 0; i < npcs.Count; i++)
        {
            _index[npcs[i].Id] = i;
            _contact[i] = world.Context.Lookup.Npcs[npcs[i].Id].Contact;
            _noticedTick[i] = _shockedTick[i] = _alarmedTick[i] = -1;
            _alarmedBy[i] = -1;
        }

        _slotOf = new int[npcs.Count];
        _placeOf = new int[npcs.Count];
        Arrange();
    }

    /// <summary>Notes who stands where in <c>WorldState.Npcs</c>: the list changes when the train brings or takes people.</summary>
    private void Arrange()
    {
        var npcs = _world.State.Npcs;
        _npcs = npcs;
        _first = npcs.Count > 0 ? npcs[0] : null;
        Array.Fill(_placeOf, -1);
        for (var i = 0; i < npcs.Count; i++)
        {
            _slotOf[i] = _index[npcs[i].Id];
            _placeOf[_slotOf[i]] = i;
        }
    }

    /// <summary>True if <c>WorldState.Npcs</c> still holds the same people (a layer change makes new ones), whoever came or went.</summary>
    private bool IsSameTown => _first is not null && _world.State.Npcs.Count > 0 && ReferenceEquals(_first, _world.State.Npcs[0]);

    /// <summary>Projections that see the player this tick.</summary>
    public int Watchers { get; private set; }

    /// <summary>The most alarming mood among the watchers (Friendly when nobody watches).</summary>
    public NpcMood WorstWatcherMood { get; private set; }

    /// <summary>
    /// Tick during which the latest strange act was first noticed (or noticed by more Projections than before, or first
    /// shocked someone); -1 = none yet. Further samples of the same continuous act (running…) do not move it.
    /// </summary>
    public long PulseTick { get; private set; } = -1;

    /// <summary>How many Projections noticed that act at once.</summary>
    public int PulseWitnesses { get; private set; }

    /// <summary>True if that act shocked at least one witness (a heavy act seen clearly).</summary>
    public bool PulseShocked { get; private set; }

    /// <summary>Tick during which a shocked witness last alarmed a bystander; -1 = never.</summary>
    public long AlarmTick { get; private set; } = -1;

    /// <summary>True if the Projection at this index of <c>WorldState.Npcs</c> noticed the act of the current pulse.</summary>
    public bool IsWitness(int npcIndex) => PulseTick >= 0 && _noticedTick[_slotOf[npcIndex]] >= PulseTick;

    /// <summary>True if that Projection was shocked by the act of the current pulse.</summary>
    public bool IsShocked(int npcIndex) => PulseTick >= 0 && _shockedTick[_slotOf[npcIndex]] >= PulseTick;

    /// <summary>
    /// Index of the witness that alarmed this Projection in the latest alarm (<see cref="AlarmTick"/>), or -1 if it was
    /// not alarmed then.
    /// </summary>
    public int AlarmedBy(int npcIndex) => AlarmTick >= 0 && _alarmedTick[_slotOf[npcIndex]] == AlarmTick && _alarmedBy[_slotOf[npcIndex]] is >= 0 and var witness
        ? _placeOf[witness]
        : -1;

    /// <summary>Call exactly once after every <see cref="World.Tick"/>. Allocates nothing.</summary>
    public void Update() => Update(_world.LastTickEvents);

    /// <summary>As <see cref="Update()"/>, with the tick's events passed in (tests).</summary>
    public void Update(IReadOnlyList<IWorldEvent> events)
    {
        if (!ReferenceEquals(_npcs, _world.State.Npcs))
        {
            if (IsSameTown) Arrange();
            else Rebuild();
        }

        CountWatchers();
        long tick = -1;
        var witnesses = 0;
        var shocked = false;
        string? action = null;
        for (var i = 0; i < events.Count; i++)
        {
            switch (events[i])
            {
                case AnomalyNoticed noticed when _index.TryGetValue(noticed.NpcId, out var n):
                    if (_noticedTick[n] != noticed.Tick) witnesses++;
                    _noticedTick[n] = noticed.Tick;
                    if (noticed.Shocked)
                    {
                        _shockedTick[n] = noticed.Tick;
                        shocked = true;
                    }

                    // A tick can hold several acts; the heaviest names the tick (it decides "same act as before?").
                    if (action is null || noticed.Shocked) action = noticed.Anomaly.ActionType;
                    tick = noticed.Tick;
                    break;
                case AlarmRaised alarm when _index.TryGetValue(alarm.NpcId, out var a) && _index.TryGetValue(alarm.WitnessId, out var w):
                    _alarmedTick[a] = alarm.Tick;
                    _alarmedBy[a] = w;
                    AlarmTick = alarm.Tick;
                    break;
            }
        }

        if (tick < 0) return;

        // Same rule as the suspicion system: the next sample of one continuous act is not a new act — it only pulses
        // again when more Projections see it than before, or when it shocks someone for the first time.
        var continuing = action == _lastNoticeAction && tick - _lastNoticeTick <= (_world.Context.SampleTicks * 3) / 2;
        if (!continuing || witnesses > PulseWitnesses || (shocked && !PulseShocked))
        {
            PulseTick = tick;
            PulseWitnesses = witnesses;
            PulseShocked = shocked;
        }

        _lastNoticeTick = tick;
        _lastNoticeAction = action;
    }

    /// <summary>Orders moods by how threatening a watcher in that mood is.</summary>
    public static int Severity(NpcMood mood) => mood switch
    {
        NpcMood.Hostile => 5,
        NpcMood.Searching => 4,
        NpcMood.Suspicious => 3,
        NpcMood.Uneasy => 2,
        NpcMood.Calming => 1,
        _ => 0,
    };

    private void CountWatchers()
    {
        var npcs = _world.State.Npcs;
        var watchers = 0;
        var worst = NpcMood.Friendly;
        for (var i = 0; i < npcs.Count; i++)
        {
            if (_contact[_slotOf[i]] || !npcs[i].SeesPlayer) continue;
            watchers++;
            if (Severity(npcs[i].Mood) > Severity(worst)) worst = npcs[i].Mood;
        }

        Watchers = watchers;
        WorstWatcherMood = worst;
    }
}
