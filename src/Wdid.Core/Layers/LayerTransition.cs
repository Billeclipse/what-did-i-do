using Wdid.Core.Config;
using Wdid.Core.Missions;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Judgment;

namespace Wdid.Core.Layers;

/// <summary>
/// Rebuilds a running <see cref="WorldState"/> for another layer, in place: a fresh town (player, Projections, items,
/// props, mission from step one) under a new seed, while the clock, the action log, the run's counters and the layer
/// history carry on. In place, because one run is one state, one log and one recording however deep it goes.
/// </summary>
public static class LayerTransition
{
    /// <summary>
    /// The seed of a stay in <paramref name="layer"/>, derived from where the run's random sequence stood — so it is
    /// new every time, and the same every time the same run is replayed.
    /// </summary>
    public static ulong SeedFor(ulong rngState, int layer)
    {
        unchecked
        {
            var z = rngState + (0x9E3779B97F4A7C15UL * (ulong)(layer + 1));
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>
    /// Ends the current stay — with the <paramref name="verdict"/> it earned — and starts one in <paramref name="layer"/>
    /// under <paramref name="carry"/> (the verdict tier that travels down; null when thrown out). <paramref name="layerConfig"/>
    /// is the new layer's composed config; the caller restores its random source to <paramref name="seed"/>.
    /// </summary>
    public static void Enter(WorldState state, GameConfig layerConfig, ObjectiveRegistry objectives, int layer, bool kickedOut, ulong seed,
        Verdict? verdict = null, string? carry = null)
    {
        var progress = state.Layer;
        progress.History.Add(new LayerVisit
        {
            Layer = progress.Number, FromTick = progress.StartTick, ToTick = state.Tick - 1, KickedOut = kickedOut,
            Carry = progress.Carry, Verdict = verdict?.Tier.Id, VerdictScore = verdict?.Score ?? 0,
        });

        var fresh = WorldStateFactory.Create(layerConfig, seed, objectives, layer, carry);
        state.RngState = seed;
        state.Player = fresh.Player;
        state.Npcs = fresh.Npcs;
        state.Riding = fresh.Riding;
        state.Items = fresh.Items;
        state.Props = fresh.Props;
        state.Mission = fresh.Mission;

        // The run's counters (episodes, collapses, games won) go on; what was in the air does not.
        state.Dream.Tension = 0;
        state.Dream.AttackPressure = 0;
        state.Dream.IsHostile = false;
        state.MiniGames.ActiveGameId = null;
        state.MiniGames.ActiveGameState = null;
        state.MiniGames.Cooldown = 0;
        state.MiniGames.SessionSuccesses = 0;

        progress.Number = layer;
        progress.Carry = fresh.Layer.Carry;
        progress.StartTick = state.Tick;
        progress.CollapsesAtStart = state.Dream.Collapses;
        progress.KickPending = false;
    }
}
