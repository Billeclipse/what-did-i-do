using Wdid.Core.Config;
using Wdid.Core.Geometry;
using Wdid.Core.Layers;
using Wdid.Core.Missions;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Simulation;

/// <summary>Creates the initial <see cref="WorldState"/> of a level from its config and a seed.</summary>
public static class WorldStateFactory
{
    /// <param name="config">Loaded data (or a layer's composed config).</param>
    /// <param name="seed">Seed of the run.</param>
    /// <param name="objectives">Objective implementations (default set when null).</param>
    /// <param name="layer">1-based layer to start in (clamped to the layers the data has).</param>
    public static WorldState Create(GameConfig config, ulong seed, ObjectiveRegistry? objectives = null, int layer = 1)
    {
        layer = Math.Clamp(layer, 1, LayerComposer.Count(config));
        config = LayerComposer.Compose(config, layer);
        var level = config.Level;
        var map = new Map.WorldMap(level);
        var start = new GridPos(level.PlayerStartX, level.PlayerStartY).Center;
        var state = new WorldState
        {
            RngState = seed,
            Player = new PlayerState { Position = start, ZoneId = map.TileAt(start).ZoneId },
            Npcs = level.Npcs.Select(n => new NpcState { Id = n.Id, Position = new GridPos(n.X, n.Y).Center }).ToList(),
            Items = level.Items.Select(i => new ItemState { Id = i.Id, Position = new GridPos(i.X, i.Y).Center, CarriedBy = i.CarriedBy }).ToList(),
            Props = level.Props.Select(p => new PropState { Id = p.Id }).ToList(),
        };
        state.Layer.Number = layer;
        MissionSystem.Begin(config, state, objectives ?? ObjectiveRegistry.CreateDefault());
        return state;
    }
}
