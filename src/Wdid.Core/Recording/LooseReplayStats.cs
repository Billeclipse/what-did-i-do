using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Recording;

/// <summary>
/// What a loose replay is judged by: hostile episodes, collapses and peak suspicion per NPC — counted up to the tick where
/// the run diverges from the recorded one (the trustworthy part) and for the whole run. Shared by SimRunner's
/// <c>--replay-loose</c> report and the playtest balance tests, so the tests assert exactly what the tool prints.
/// </summary>
public sealed class LooseReplayStats
{
    private readonly World _world;
    private readonly ReplayDivergence? _divergence;
    private readonly Dictionary<string, float> _peakUntil = new();
    private readonly Dictionary<string, float> _peakWhole = new();
    private bool _frozen;

    /// <param name="world">The loosely replayed world.</param>
    /// <param name="divergence">Its divergence check, or null when the recorded data is not available (nothing is ever frozen then).</param>
    public LooseReplayStats(World world, ReplayDivergence? divergence)
    {
        _world = world;
        _divergence = divergence;
    }

    /// <summary>Hostile episodes started before the run diverged.</summary>
    public int HostileUntilDivergence { get; private set; }

    /// <summary>Dream collapses before the run diverged.</summary>
    public int CollapsesUntilDivergence { get; private set; }

    /// <summary>When an NPC was first hostile before the run diverged (seconds), or null.</summary>
    public double? FirstHostileSeconds { get; private set; }

    /// <summary>Peak suspicion per NPC before the run diverged.</summary>
    public IReadOnlyDictionary<string, float> PeakUntilDivergence => _peakUntil;

    /// <summary>Peak suspicion per NPC over the whole run (past the divergence it is no longer evidence).</summary>
    public IReadOnlyDictionary<string, float> PeakWholeRun => _peakWhole;

    /// <summary>The highest suspicion any NPC reached before the run diverged.</summary>
    public float HighestPeakUntilDivergence => _peakUntil.Count == 0 ? 0 : _peakUntil.Values.Max();

    /// <summary>How many NPCs reached at least <paramref name="suspicion"/> before the run diverged.</summary>
    public int NpcsReaching(float suspicion) => _peakUntil.Values.Count(v => v >= suspicion);

    /// <summary>Call after each tick of the loose world (after <see cref="ReplayDivergence.AfterTick"/>).</summary>
    public void AfterTick()
    {
        var s = _world.State;
        foreach (var npc in s.Everyone) _peakWhole[npc.Id] = MathF.Max(_peakWhole.GetValueOrDefault(npc.Id), npc.Suspicion);
        if (_frozen) return;
        if (_divergence?.Diverged == true)
        {
            _frozen = true; // the diverging tick itself no longer counts
            return;
        }

        foreach (var npc in s.Everyone) _peakUntil[npc.Id] = MathF.Max(_peakUntil.GetValueOrDefault(npc.Id), npc.Suspicion);
        HostileUntilDivergence = s.Dream.HostileEpisodes;
        CollapsesUntilDivergence = s.Dream.Collapses;
        if (FirstHostileSeconds is null && s.Npcs.Any(n => n.Mood == NpcMood.Hostile)) FirstHostileSeconds = _world.TimeSeconds;
    }
}
