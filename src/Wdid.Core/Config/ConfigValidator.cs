using System.Globalization;
using Wdid.Core.Geometry;
using Wdid.Core.Layers;
using Wdid.Core.Map;
using Wdid.Core.Missions;
using Wdid.Core.Simulation;

namespace Wdid.Core.Config;

/// <summary>
/// Catches data mistakes (ragged map rows, unknown legend keys, NPCs routed into walls…) at load time with
/// readable messages, instead of as odd behaviour minutes into a run.
/// </summary>
public static class ConfigValidator
{
    /// <summary>Returns a list of human-readable problems (empty = valid).</summary>
    public static IReadOnlyList<string> Validate(GameConfig config, ObjectiveRegistry? objectives = null)
    {
        objectives ??= ObjectiveRegistry.CreateDefault();
        var errors = ValidateData(config, objectives);
        if (errors.Count == 0) ValidateLayers(config, objectives, errors); // layers are checked against sound base data
        return errors;
    }

    /// <summary>Everything but the layers: balance, norms, level and mission of one config as it would be played.</summary>
    private static List<string> ValidateData(GameConfig config, ObjectiveRegistry objectives)
    {
        var errors = new List<string>();
        ValidateBalance(config.Balance, errors);
        ValidateNorms(config, errors);
        ValidateLevel(config.Level, errors);
        if (errors.Count > 0) return errors; // the checks below need a well-formed map

        var reachable = Reachability(config.Level, out var width, out var height);
        var validation = new ObjectiveValidation(config, reachable, width, height);
        ValidateReachability(config, validation, errors);
        ValidateMission(config, objectives, validation, errors);
        if (errors.Count == 0) ValidateCheckpointDistances(config, objectives, validation, errors);
        return errors;
    }

    /// <summary>
    /// The layers' own values, the promise that the first layer is the base balance, and — by composing each deeper
    /// layer and validating the result like any data set — everything the modifiers and extra watchers could break.
    /// </summary>
    private static void ValidateLayers(GameConfig config, ObjectiveRegistry objectives, List<string> errors)
    {
        if (config.Layers is not { } layers) return;
        if (layers.Layers.Count == 0)
        {
            errors.Add("layers: no layers.");
            return;
        }

        var ids = new HashSet<string>();
        var level = config.Level;
        var taken = new Dictionary<GridPos, string> { [new GridPos(level.PlayerStartX, level.PlayerStartY)] = "the player start" };
        foreach (var step in config.Mission.Steps) taken.TryAdd(new GridPos(step.CheckpointX, step.CheckpointY), $"the checkpoint of step '{step.Id}'");
        foreach (var spot in level.HidingSpots) taken.TryAdd(new GridPos(spot.X, spot.Y), $"hiding spot '{spot.Id}'");

        for (var i = 0; i < layers.Layers.Count; i++)
        {
            var l = layers.Layers[i];
            var where = $"layers: layer {i + 1} ('{l.Id}')";
            void Scale(string name, float value, bool zeroAllowed = false)
            {
                if (!(value > 0 || (zeroAllowed && value == 0)) || float.IsInfinity(value))
                    errors.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: {name} ({value}) must be {(zeroAllowed ? "≥" : ">")} 0."));
            }

            if (string.IsNullOrWhiteSpace(l.Id) || !ids.Add(l.Id)) errors.Add($"{where}: needs a unique id.");
            if (string.IsNullOrWhiteSpace(l.Name)) errors.Add($"{where}: needs a name (the HUD shows it).");
            Scale("normWeightScale", l.NormWeightScale);
            Scale("suspicionGainScale", l.SuspicionGainScale);
            Scale("suspicionDecayScale", l.SuspicionDecayScale, zeroAllowed: true);
            Scale("shockRadiusScale", l.ShockRadiusScale);
            Scale("alarmRadiusScale", l.AlarmRadiusScale, zeroAllowed: true);
            Scale("visionRangeScale", l.VisionRangeScale);
            Scale("visionAngleScale", l.VisionAngleScale);
            Scale("tensionScale", l.TensionScale);
            if (l.Distortion is < 0 or > 1 || float.IsNaN(l.Distortion))
                errors.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: distortion ({l.Distortion}) must be 0 to 1."));
            if (l.PaletteShift is < -0.5f or > 0.5f || float.IsNaN(l.PaletteShift))
                errors.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: paletteShift ({l.PaletteShift}) must be −0.5 to 0.5 (turns of hue)."));
            if (l.CollapsesToKick < 0) errors.Add($"{where}: collapsesToKick ({l.CollapsesToKick}) must be ≥ 0 (0 = never).");

            if (i == 0)
            {
                if (!LayerComposer.IsNeutral(l))
                    errors.Add($"{where}: the first layer must be the base balance (every scale 1, no extra watchers) — tests, scripts and playtest recordings are measured against it.");
                if (l.CollapsesToKick != 0) errors.Add($"{where}: collapsesToKick must be 0 in the first layer — there is no layer above it.");
                continue;
            }

            var perception = config.Balance.Perception;
            if (perception.VisionHalfAngleDegrees * l.VisionAngleScale > 179f)
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{where}: visionAngleScale ({l.VisionAngleScale}) widens the vision cone beyond 179° half-angle."));
            if (config.Balance.Suspicion.ShockSuspicion > 0 && l.ShockRadiusScale > 0 && LayerComposer.ShockMinStrength(config.Balance, l.ShockRadiusScale) <= 0)
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{where}: shockRadiusScale ({l.ShockRadiusScale}) reaches beyond sight — every glimpsed heavy act would shock; keep it below {perception.VisionStrength / (perception.VisionStrength - config.Balance.Suspicion.ShockMinStrength):0.##}."));
            foreach (var watcher in l.ExtraWatchers)
            {
                if (watcher.Contact || watcher.ChecksTickets)
                    errors.Add($"{where}: extra watcher '{watcher.Id}' may not be a contact or a ticket inspector — the mission must not depend on a layer.");
                if (taken.TryGetValue(new GridPos(watcher.X, watcher.Y), out var what))
                    errors.Add($"{where}: extra watcher '{watcher.Id}' stands on {what} ({watcher.X},{watcher.Y}).");
            }

            if (errors.Count > 0) continue;
            foreach (var problem in ValidateData(LayerComposer.Compose(config, i + 1), objectives))
                errors.Add($"{where}: {problem}");
        }
    }

    private static void ValidateBalance(BalanceConfig b, List<string> errors)
    {
        if (b.Simulation.TickSeconds <= 0) errors.Add("balance: simulation.tickSeconds must be > 0.");
        var s = b.States;
        void Order(string what, params (string Name, float Value)[] ascending)
        {
            for (var i = 1; i < ascending.Length; i++)
                if (!(ascending[i - 1].Value < ascending[i].Value))
                    errors.Add($"balance: states.{ascending[i - 1].Name} ({ascending[i - 1].Value}) must be below states.{ascending[i].Name} ({ascending[i].Value}) — {what}.");
        }

        Order("thresholds must rise Friendly → Uneasy → Suspicious → Hostile",
            ("friendlyBelow", s.FriendlyBelow), ("uneasyExit", s.UneasyExit), ("uneasyEnter", s.UneasyEnter),
            ("suspiciousEnter", s.SuspiciousEnter), ("hostileEnter", s.HostileEnter));
        Order("hysteresis: leaving Suspicious must land in the Uneasy band",
            ("uneasyExit", s.UneasyExit), ("suspiciousExit", s.SuspiciousExit), ("suspiciousEnter", s.SuspiciousEnter));
        Order("searchers must calm down below the hostile threshold",
            ("friendlyBelow", s.FriendlyBelow), ("searchingExit", s.SearchingExit), ("hostileEnter", s.HostileEnter));
        if (s.HostileEnter > 1) errors.Add("balance: states.hostileEnter must be ≤ 1 (suspicion is 0..1).");
        if (s.MinStateSeconds < 0) errors.Add("balance: states.minStateSeconds must be ≥ 0.");
        var su = b.Suspicion;
        if (su.ShockSuspicion is < 0 or > 1) errors.Add($"balance: suspicion.shockSuspicion ({su.ShockSuspicion}) must be 0 (off) to 1.");
        if (su.ShockSuspicion > 0 && (su.ShockMinWeight <= 0 || su.ShockMinStrength <= 0))
            errors.Add("balance: suspicion.shockMinWeight and shockMinStrength must be > 0 when shockSuspicion is set — otherwise every glimpsed act would shock.");
        if (su.AlertRadius < 0) errors.Add($"balance: suspicion.alertRadius ({su.AlertRadius}) must be ≥ 0 (0 = off).");
        if (su.AlertShare is < 0 or > 1) errors.Add($"balance: suspicion.alertShare ({su.AlertShare}) must be 0 to 1.");
        if (su.AlertRadius > 0 && su.ShockSuspicion <= 0)
            errors.Add("balance: suspicion.alertRadius needs shockSuspicion > 0 — only a shocked witness raises the alarm.");
        var residual = b.Tension.CollapseResidualSuspicion;
        if (residual < 0 || residual >= s.HostileEnter)
            errors.Add($"balance: tension.collapseResidualSuspicion ({residual}) must be ≥ 0 and below states.hostileEnter ({s.HostileEnter}) — a collapse must end the chase.");
    }

    private static void ValidateNorms(GameConfig config, List<string> errors)
    {
        var normIds = new HashSet<string>();
        foreach (var norm in config.Norms.Norms)
            if (!normIds.Add(norm.Id)) errors.Add($"norms: duplicate norm id '{norm.Id}'.");
        foreach (var zone in config.Level.Zones)
            foreach (var key in zone.NormWeights.Keys.Where(k => !normIds.Contains(k)))
                errors.Add($"level: zone '{zone.Id}' weights unknown norm '{key}'.");
        foreach (var step in config.Mission.Steps)
            foreach (var key in step.NormWeights.Keys.Where(k => !normIds.Contains(k)))
                errors.Add($"mission: step '{step.Id}' weights unknown norm '{key}'.");
    }

    /// <summary>Tiles the player can walk to from the start (8 directions, no corner cutting — like the A* planner).</summary>
    private static bool[] Reachability(LevelConfig level, out int width, out int height)
    {
        var map = new WorldMap(level);
        width = map.Width;
        height = map.Height;
        var reachable = new bool[width * height];
        var queue = new Queue<GridPos>();
        var start = new GridPos(level.PlayerStartX, level.PlayerStartY);
        reachable[(start.Y * width) + start.X] = true;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new GridPos(p.X + dx, p.Y + dy);
                if (!map.IsWalkable(n) || reachable[(n.Y * width) + n.X]) continue;
                if (dx != 0 && dy != 0 && (!map.IsWalkable(new GridPos(p.X + dx, p.Y)) || !map.IsWalkable(new GridPos(p.X, p.Y + dy)))) continue;
                reachable[(n.Y * width) + n.X] = true;
                queue.Enqueue(n);
            }
        }

        return reachable;
    }

    private static void ValidateReachability(GameConfig config, ObjectiveValidation v, List<string> errors)
    {
        var range = config.Balance.Player.InteractRange;
        foreach (var spot in config.Level.HidingSpots.Where(s => !v.IsReachable(new GridPos(s.X, s.Y))))
            errors.Add($"level: hiding spot '{spot.Id}' cannot be reached from the player start.");
        foreach (var item in config.Level.Items.Where(i => !v.CanGetWithin(i.X, i.Y, range)))
            errors.Add($"level: item '{item.Id}' cannot be reached from the player start.");
        foreach (var prop in config.Level.Props.Where(p => p.Interaction is not null && !v.CanGetWithin(p.X, p.Y, range)))
            errors.Add($"level: prop '{prop.Id}' cannot be reached from the player start.");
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

    /// <summary>
    /// A collapse must never carry the player towards the goal: each checkpoint must be at least as far (walking) from its
    /// step's goal as the place the step starts — where a careful player stands when it begins: the player start, then
    /// the goal tile of the previous step nearest to where that step started.
    /// </summary>
    private static void ValidateCheckpointDistances(GameConfig config, ObjectiveRegistry objectives, ObjectiveValidation v, List<string> errors)
    {
        var start = new GridPos(config.Level.PlayerStartX, config.Level.PlayerStartY);
        foreach (var step in config.Mission.Steps)
        {
            v.StepId = step.Id;
            if (!objectives.TryGet(step.Objective.Type, out var objective)) return;
            var goal = objective.GoalTiles(step.Objective, v).ToList();
            if (goal.Count == 0) return; // unknown goal: nor do we know where the next step starts

            var toGoal = v.WalkDistances(goal);
            var checkpoint = new GridPos(step.CheckpointX, step.CheckpointY);
            var fromStart = v.DistanceAt(toGoal, start);
            var fromCheckpoint = v.DistanceAt(toGoal, checkpoint);
            if (fromCheckpoint + 0.01f < fromStart)
                errors.Add(v.Error(string.Create(CultureInfo.InvariantCulture,
                    $"checkpoint ({checkpoint.X},{checkpoint.Y}) is {fromCheckpoint:0.0} tiles from the goal, closer than where the step starts ({start.X},{start.Y}: {fromStart:0.0}) — a collapse would carry the player forward.")));

            var fromHere = v.WalkDistances(new[] { start });
            start = goal.OrderBy(t => v.DistanceAt(fromHere, t)).ThenBy(t => t.Y).ThenBy(t => t.X).First();
        }
    }

    private static void ValidateMission(GameConfig config, ObjectiveRegistry objectives, ObjectiveValidation v, List<string> errors)
    {
        if (config.Mission.Steps.Count == 0) errors.Add("mission: no steps.");
        var stepIds = new HashSet<string>();
        var map = new WorldMap(config.Level);
        foreach (var step in config.Mission.Steps)
        {
            v.StepId = step.Id;
            if (!stepIds.Add(step.Id)) errors.Add($"mission: duplicate step id '{step.Id}'.");

            var checkpoint = new GridPos(step.CheckpointX, step.CheckpointY);
            if (!map.IsWalkable(checkpoint)) errors.Add(v.Error($"checkpoint ({checkpoint.X},{checkpoint.Y}) is not walkable."));
            else if (map.ZoneHasTag(map.TileAt(checkpoint).ZoneId, WellKnownTags.Restricted))
                errors.Add(v.Error($"checkpoint ({checkpoint.X},{checkpoint.Y}) is in a restricted zone."));
            else if (!v.IsReachable(checkpoint)) errors.Add(v.Error($"checkpoint ({checkpoint.X},{checkpoint.Y}) cannot be reached."));

            if (step.StartTrain is { } train && (train.WaitSeconds <= 0 || train.NextTrainSeconds <= 0))
                errors.Add(v.Error("startTrain needs waitSeconds > 0 and nextTrainSeconds > 0."));

            if (!objectives.TryGet(step.Objective.Type, out var objective))
            {
                errors.Add(v.Error($"has unknown objective type '{step.Objective.Type}' (known: {string.Join(", ", objectives.Types)})."));
                continue;
            }

            errors.AddRange(objective.Validate(step.Objective, v));
        }
    }
}
