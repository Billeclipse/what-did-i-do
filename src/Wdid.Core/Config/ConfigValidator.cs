namespace Wdid.Core.Config;

/// <summary>
/// Catches data mistakes (ragged map rows, unknown legend keys, NPCs routed into walls…) at load time with
/// readable messages, instead of as odd behaviour minutes into a run.
/// </summary>
public static class ConfigValidator
{
    /// <summary>Returns a list of human-readable problems (empty = valid).</summary>
    public static IReadOnlyList<string> Validate(GameConfig config)
    {
        var errors = new List<string>();
        ValidateLevel(config.Level, errors);
        ValidateMission(config, errors);
        if (config.Balance.Simulation.TickSeconds <= 0) errors.Add("balance: simulation.tickSeconds must be > 0.");
        var normIds = new HashSet<string>();
        foreach (var norm in config.Norms.Norms)
            if (!normIds.Add(norm.Id)) errors.Add($"norms: duplicate norm id '{norm.Id}'.");
        return errors;
    }

    private static void ValidateLevel(LevelConfig level, List<string> errors)
    {
        if (level.Rows.Count == 0) { errors.Add("level: no rows."); return; }
        var width = level.Rows[0].Length;
        var zones = level.Zones.Select(z => z.Id).ToHashSet();
        foreach (var (key, entry) in level.Legend)
        {
            if (key.Length != 1) errors.Add($"level: legend key '{key}' must be a single character.");
            if (!level.TileKinds.ContainsKey(entry.Kind)) errors.Add($"level: legend '{key}' uses unknown kind '{entry.Kind}'.");
            if (entry.Zone is not null && !zones.Contains(entry.Zone)) errors.Add($"level: legend '{key}' uses unknown zone '{entry.Zone}'.");
        }

        for (var y = 0; y < level.Rows.Count; y++)
        {
            var row = level.Rows[y];
            if (row.Length != width) errors.Add($"level: row {y} has length {row.Length}, expected {width}.");
            foreach (var ch in row.Distinct())
                if (!level.Legend.ContainsKey(ch.ToString())) errors.Add($"level: row {y} uses unknown character '{ch}'.");
        }

        if (errors.Count > 0) return;

        bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < width && y < level.Rows.Count;
        TileKindConfig KindAt(int x, int y) => level.TileKinds[level.Legend[level.Rows[y][x].ToString()].Kind];
        bool Walkable(int x, int y) => InBounds(x, y) && KindAt(x, y).Walkable;

        if (!Walkable(level.PlayerStartX, level.PlayerStartY)) errors.Add("level: player start is not walkable.");
        var ids = new HashSet<string>();
        foreach (var npc in level.Npcs)
        {
            if (!ids.Add(npc.Id)) errors.Add($"level: duplicate id '{npc.Id}'.");
            if (!Walkable(npc.X, npc.Y)) errors.Add($"level: NPC '{npc.Id}' starts on a non-walkable tile.");
            if (npc.Routine.Count == 0) errors.Add($"level: NPC '{npc.Id}' has an empty routine.");
            foreach (var step in npc.Routine)
                if (!Walkable(step.X, step.Y)) errors.Add($"level: NPC '{npc.Id}' routine tile ({step.X},{step.Y}) is not walkable.");
        }

        foreach (var spot in level.HidingSpots)
        {
            if (!ids.Add(spot.Id)) errors.Add($"level: duplicate id '{spot.Id}'.");
            if (!Walkable(spot.X, spot.Y)) errors.Add($"level: hiding spot '{spot.Id}' is not on a walkable tile.");
        }

        foreach (var item in level.Items)
        {
            if (!ids.Add(item.Id)) errors.Add($"level: duplicate id '{item.Id}'.");
            if (!InBounds(item.X, item.Y)) errors.Add($"level: item '{item.Id}' is out of bounds.");
        }

        foreach (var prop in level.Props)
        {
            if (!ids.Add(prop.Id)) errors.Add($"level: duplicate id '{prop.Id}'.");
            if (!InBounds(prop.X, prop.Y)) errors.Add($"level: prop '{prop.Id}' is out of bounds.");
        }
    }

    private static void ValidateMission(GameConfig config, List<string> errors)
    {
        if (config.Mission.Steps.Count == 0) errors.Add("mission: no steps.");
        var known = config.Level.Npcs.Select(n => n.Id).Concat(config.Level.Props.Select(p => p.Id)).ToHashSet();
        var zones = config.Level.Zones.Select(z => z.Id).ToHashSet();
        var validTypes = new HashSet<string> { "interact", "hold_item", "reach_zone", "catch_train", "give_item" };
        foreach (var step in config.Mission.Steps)
        {
            var o = step.Objective;
            if (!validTypes.Contains(o.Type)) errors.Add($"mission: step '{step.Id}' has unknown objective type '{o.Type}'.");
            if (o.Target is not null && !known.Contains(o.Target)) errors.Add($"mission: step '{step.Id}' targets unknown '{o.Target}'.");
            if (o.Zone is not null && !zones.Contains(o.Zone)) errors.Add($"mission: step '{step.Id}' uses unknown zone '{o.Zone}'.");
        }
    }
}
