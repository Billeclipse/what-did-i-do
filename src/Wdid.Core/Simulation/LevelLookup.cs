using Wdid.Core.Config;

namespace Wdid.Core.Simulation;

/// <summary>Fast id → config lookups for the level's NPCs, items, props and hiding spots.</summary>
public sealed class LevelLookup
{
    public LevelLookup(LevelConfig level)
    {
        Npcs = level.Npcs.ToDictionary(n => n.Id);
        Items = level.Items.ToDictionary(i => i.Id);
        Props = level.Props.ToDictionary(p => p.Id);
        HidingSpots = level.HidingSpots.ToDictionary(h => h.Id);
    }

    public IReadOnlyDictionary<string, NpcConfig> Npcs { get; }
    public IReadOnlyDictionary<string, ItemConfig> Items { get; }
    public IReadOnlyDictionary<string, PropConfig> Props { get; }
    public IReadOnlyDictionary<string, HidingSpotConfig> HidingSpots { get; }

    /// <summary>Display name for any id (NPC, item, prop, hiding spot), or the id itself.</summary>
    public string NameOf(string id) =>
        Npcs.TryGetValue(id, out var n) ? n.Name :
        Items.TryGetValue(id, out var i) ? i.Name :
        Props.TryGetValue(id, out var p) ? p.Kind.Replace('_', ' ') :
        HidingSpots.TryGetValue(id, out var h) ? h.Kind.Replace('_', ' ') : id;
}
