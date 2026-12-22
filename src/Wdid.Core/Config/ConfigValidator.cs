using System.Globalization;
using Wdid.Core.Geometry;
using Wdid.Core.Hints;
using Wdid.Core.Layers;
using Wdid.Core.Map;
using Wdid.Core.Missions;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;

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
        ValidateVerdicts(config, errors);
        ValidateHints(config, errors);
        ValidateTitles(config, errors);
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

        var validation = ObjectiveValidation.Create(config);
        ValidateReachability(config, validation, errors);
        ValidateHunters(config, errors);
        ValidateMission(config, objectives, validation, errors);
        if (errors.Count == 0) ValidateCheckpointDistances(config, objectives, validation, errors);
        ValidateRoles(config, errors);
        return errors;
    }

    /// <summary>Every cause the chooser can name has its lines, and a hint stays at least as long as a silent blackout.</summary>
    private static void ValidateHints(GameConfig config, List<string> errors)
    {
        if (config.Hints is not { } h) return;
        if (!(h.Seconds >= config.Balance.Pressure.BlackoutSeconds)) errors.Add("hints: seconds must be at least pressure.blackoutSeconds.");
        var needed = h.Causes.ContainsKey(HintCauses.Watched) ? HintCauses.All : HintCauses.BeforeEveryLossHadAHint;
        foreach (var cause in needed.Where(c => !h.Causes.ContainsKey(c))) errors.Add($"hints: no lines for cause '{cause}'.");
        foreach (var (cause, lines) in h.Causes)
        {
            if (!HintCauses.All.Contains(cause)) errors.Add($"hints: unknown cause '{cause}' (known: {string.Join(", ", HintCauses.All)}).");
            if (lines.Count == 0 || lines.Any(string.IsNullOrWhiteSpace)) errors.Add($"hints: cause '{cause}' needs lines, none of them empty.");
        }
    }

    /// <summary>Every run gets a title, every title asks for numbers that exist, and there is a goal whatever was reached.</summary>
    private static void ValidateTitles(GameConfig config, List<string> errors)
    {
        if (config.Titles is not { } t) return;
        if (t.Titles.Count == 0 || t.Titles[^1].When.Count > 0) errors.Add("titles: the last title must have no conditions, so that every run gets one.");
        foreach (var title in t.Titles.SkipLast(1).Where(x => x.When.Count == 0)) errors.Add($"titles: '{title.Id}' has no conditions, so no title after it is ever given.");
        foreach (var id in t.Titles.GroupBy(x => x.Id).Where(g => g.Count() > 1).Select(g => g.Key)) errors.Add($"titles: id '{id}' is used twice.");
        foreach (var title in t.Titles)
        {
            if (string.IsNullOrWhiteSpace(title.Title) || string.IsNullOrWhiteSpace(title.Text)) errors.Add($"titles: '{title.Id}' needs a title and a text.");
            foreach (var c in title.When)
            {
                if (!RunStats.Names.Contains(c.Stat)) errors.Add($"titles: '{title.Id}' asks for unknown stat '{c.Stat}' (known: {string.Join(", ", RunStats.Names)}).");
                if (c.Min is null && c.Max is null) errors.Add($"titles: '{title.Id}' needs a min or a max for '{c.Stat}'.");
            }
        }

        if (config.Verdicts is not { } v) return; // without verdicts there are no goals to miss
        var goals = v.Tiers.SkipLast(1).Select(x => x.Id).Append(TitlesConfig.FasterGoal).ToList();
        foreach (var goal in goals.Where(g => string.IsNullOrWhiteSpace(t.Goals.GetValueOrDefault(g)))) errors.Add($"titles: no goal '{goal}'.");
        foreach (var goal in t.Goals.Keys.Except(goals)) errors.Add($"titles: unknown goal '{goal}' (known: {string.Join(", ", goals)}).");
    }

    /// <summary>The verdict rules and the scale: usable rules, tiers that rise and end open.</summary>
    private static void ValidateVerdicts(GameConfig config, List<string> errors)
    {
        if (config.Verdicts is not { } v) return;
        if (v.Rules.Count == 0) errors.Add("verdicts: no rules — every stay would get the mildest verdict.");
        var ruleIds = new HashSet<string>();
        foreach (var rule in v.Rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Id) || !ruleIds.Add(rule.Id)) errors.Add($"verdicts: rule '{rule.Id}' needs a unique id.");
            if (string.IsNullOrWhiteSpace(rule.Action)) errors.Add($"verdicts: rule '{rule.Id}' needs an action (the log record type it scores).");
            if (!(rule.Score > 0)) errors.Add(string.Create(CultureInfo.InvariantCulture, $"verdicts: rule '{rule.Id}' score ({rule.Score}) must be > 0."));
            if (string.IsNullOrWhiteSpace(rule.Reason)) errors.Add($"verdicts: rule '{rule.Id}' needs a reason.");
        }

        if (v.Tiers.Count < 2)
        {
            errors.Add("verdicts: at least two tiers are needed — one verdict for everyone is no verdict.");
            return;
        }

        var tierIds = new HashSet<string>();
        for (var i = 0; i < v.Tiers.Count; i++)
        {
            var tier = v.Tiers[i];
            var last = i == v.Tiers.Count - 1;
            if (string.IsNullOrWhiteSpace(tier.Id) || !tierIds.Add(tier.Id)) errors.Add($"verdicts: tier '{tier.Id}' needs a unique id.");
            if (string.IsNullOrWhiteSpace(tier.Title) || string.IsNullOrWhiteSpace(tier.Text)) errors.Add($"verdicts: tier '{tier.Id}' needs a title and a text.");
            if (last && tier.Below is not null) errors.Add($"verdicts: the last tier ('{tier.Id}') must have no 'below' — it takes every remaining score.");
            if (last) continue;
            if (tier.Below is not { } below) errors.Add($"verdicts: tier '{tier.Id}' needs 'below' — only the last tier is open.");
            else if (below is <= 0 or > 1) errors.Add(string.Create(CultureInfo.InvariantCulture, $"verdicts: tier '{tier.Id}' below ({below}) must be above 0 and at most 1 (scores are 0..1)."));
            else if (i > 0 && v.Tiers[i - 1].Below is { } before && !(below > before))
                errors.Add(string.Create(CultureInfo.InvariantCulture, $"verdicts: tier '{tier.Id}' below ({below}) must be higher than the tier before it ({before})."));
        }
    }

    /// <summary>
    /// What a verdict carries into the next layer: known tiers, sane values, never a reward for a worse verdict, and
    /// enough watchers in every layer for the change it asks for.
    /// </summary>
    private static void ValidateCarry(GameConfig config, LayersConfig layers, List<string> errors)
    {
        if (layers.VerdictCarry.Count == 0) return;
        if (config.Verdicts is not { } verdicts)
        {
            errors.Add("layers: verdictCarry needs verdicts.json — without verdicts nothing can carry.");
            return;
        }

        var order = verdicts.Tiers.Select(t => t.Id).ToList();
        foreach (var (tier, carry) in layers.VerdictCarry)
        {
            var where = $"layers: verdictCarry '{tier}'";
            if (!order.Contains(tier)) errors.Add($"{where}: no such verdict tier (known: {string.Join(", ", order)}).");
            if (!(carry.SuspicionGainScale > 0)) errors.Add(string.Create(CultureInfo.InvariantCulture, $"{where}: suspicionGainScale ({carry.SuspicionGainScale}) must be > 0."));
            if (!(carry.StartSuspicion >= 0 && carry.StartSuspicion < config.Balance.States.SuspiciousEnter))
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{where}: startSuspicion ({carry.StartSuspicion}) must be ≥ 0 and below states.suspiciousEnter ({config.Balance.States.SuspiciousEnter}) — a layer may start on edge, not already after you."));
            for (var i = 1; i < layers.Layers.Count; i++)
            {
                var l = layers.Layers[i];
                if (-carry.Watchers > l.ExtraWatchers.Count)
                    errors.Add($"{where}: watchers {carry.Watchers} drops more than layer {i + 1} ('{l.Id}') has ({l.ExtraWatchers.Count} extraWatchers).");
                if (carry.Watchers > l.ReserveWatchers.Count)
                    errors.Add($"{where}: watchers +{carry.Watchers} needs that many reserveWatchers in layer {i + 1} ('{l.Id}'), which has {l.ReserveWatchers.Count}.");
            }
        }

        // Along the scale, mildest verdict first: a worse verdict must never start the next layer easier.
        VerdictCarryConfig? previous = null;
        string? previousTier = null;
        foreach (var tier in order)
        {
            if (!layers.VerdictCarry.TryGetValue(tier, out var carry)) carry = new VerdictCarryConfig();
            if (previous is not null && (carry.StartSuspicion < previous.StartSuspicion || carry.SuspicionGainScale < previous.SuspicionGainScale || carry.Watchers < previous.Watchers))
                errors.Add($"layers: verdictCarry '{tier}' starts the next layer easier than the milder verdict '{previousTier}' — a worse verdict must never be rewarded.");
            previous = carry;
            previousTier = tier;
        }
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

        ValidateCarry(config, layers, errors);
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
            if (l.Roles is { } layerRoles) ValidateLayerRoles(config, layerRoles, where, errors);

            if (i == 0)
            {
                if (!LayerComposer.IsNeutral(l))
                    errors.Add($"{where}: the first layer must be the base balance (every scale 1, no extra, reserve or changed people, no bend-proof props, no role values) — tests, scripts and playtest recordings are measured against it.");
                continue;
            }

            var perception = config.Balance.Perception;
            if (perception.VisionHalfAngleDegrees * l.VisionAngleScale > 179f)
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{where}: visionAngleScale ({l.VisionAngleScale}) widens the vision cone beyond 179° half-angle."));
            if (config.Balance.Suspicion.ShockSuspicion > 0 && l.ShockRadiusScale > 0 && LayerComposer.ShockMinStrength(config.Balance, l.ShockRadiusScale) <= 0)
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"{where}: shockRadiusScale ({l.ShockRadiusScale}) reaches beyond sight — every glimpsed heavy act would shock; keep it below {perception.VisionStrength / (perception.VisionStrength - config.Balance.Suspicion.ShockMinStrength):0.##}."));
            foreach (var watcher in l.ExtraWatchers.Concat(l.ReserveWatchers))
            {
                if (watcher.Contact || watcher.ChecksTickets)
                    errors.Add($"{where}: extra watcher '{watcher.Id}' may not be a contact or a ticket inspector — the mission must not depend on a layer.");
                if (taken.TryGetValue(new GridPos(watcher.X, watcher.Y), out var what))
                    errors.Add($"{where}: extra watcher '{watcher.Id}' stands on {what} ({watcher.X},{watcher.Y}).");
            }

            foreach (var changed in l.ChangedNpcs)
            {
                if (level.Npcs.FirstOrDefault(n => n.Id == changed.Id) is not { } original) errors.Add($"{where}: changedNpcs: the level has no NPC '{changed.Id}'.");
                else if (original.Contact != changed.Contact || original.ChecksTickets != changed.ChecksTickets || original.Staff != changed.Staff)
                    errors.Add($"{where}: changedNpcs: '{changed.Id}' must keep its job (contact, checksTickets, staff) — the mission must not depend on a layer.");
            }

            foreach (var id in l.BendProof.Where(id => !level.Props.Any(p => p.Id == id && p.Bendable))) errors.Add($"{where}: bendProof: no bendable prop '{id}'.");
            foreach (var p in level.Props.Where(p => l.BendProof.Contains(p.Id) && p.Locked && p.UnlockItem is null))
                errors.Add($"{where}: bendProof: '{p.Id}' has no key, so nothing could open it.");
            if (errors.Count > 0) continue;

            // The layer as it is played with every watcher it can ever have (a bad verdict adds the reserve): if that
            // town is sound, so is every smaller one.
            var fullest = config with { Layers = layers with { Layers = layers.Layers.Select((x, n) => n == i ? x with { ExtraWatchers = x.ExtraWatchers.Concat(x.ReserveWatchers).ToList(), ReserveWatchers = Array.Empty<NpcConfig>() } : x).ToList() } };
            foreach (var problem in ValidateData(LayerComposer.Compose(fullest, i + 1), objectives))
                errors.Add($"{where}: {problem}");
        }
    }

    private static void ValidateBalance(BalanceConfig b, List<string> errors)
    {
        if (b.Simulation.TickSeconds <= 0) errors.Add("balance: simulation.tickSeconds must be > 0.");
        var s = b.States;
        if (!(b.Player.WalkSpeed < b.Npc.ChaseSpeed && b.Npc.ChaseSpeed < b.Player.RunSpeed))
            errors.Add(string.Create(CultureInfo.InvariantCulture,
                $"balance: npc.chaseSpeed ({b.Npc.ChaseSpeed}) must lie between player.walkSpeed ({b.Player.WalkSpeed}) and player.runSpeed ({b.Player.RunSpeed}) — walking never outruns a chase, sprinting does."));
        var pr = b.Pressure;
        if (!(pr.SprintSeconds >= 0)) errors.Add("balance: pressure.sprintSeconds must be ≥ 0 (0 = unlimited).");
        if (pr.SprintSeconds > 0 && !(pr.SprintRecoverSeconds > 0)) errors.Add("balance: pressure.sprintRecoverSeconds must be > 0 — a winded player must get their breath back.");
        if (!(pr.BlackoutSeconds >= 0)) errors.Add("balance: pressure.blackoutSeconds must be ≥ 0.");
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
        if (b.Suspicion.BendShockHearingRadius < 0 || b.Hiding.MarkRange < 0 || b.Hiding.StaySeconds < 0) errors.Add("balance: suspicion.bendShockHearingRadius, hiding.markRange and hiding.staySeconds must not be negative.");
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

    /// <summary>
    /// Roles refer to real zones, hiding spots, NPCs and norm entries; a uniform spot belongs to one role only (otherwise
    /// putting one on would be ambiguous), and some norm must judge the acts only roles produce.
    /// </summary>
    private static void ValidateRoles(GameConfig config, List<string> errors)
    {
        if (config.Roles is not { } roles) return;
        if (!(roles.ChangeSeconds > 0)) errors.Add("roles: changeSeconds must be > 0.");
        if (!(roles.KnownDisguiseGainMultiplier >= 1))
            errors.Add("roles: knownDisguiseGainMultiplier must be >= 1 (knowing the truth never makes anyone less suspicious).");
        if (roles.Roles.Count == 0) errors.Add("roles: no roles (leave roles.json out instead).");
        foreach (var action in new[] { ActionTypes.ChangeClothes, ActionTypes.OutOfRoleZone })
            if (roles.Roles.Count > 0 && !config.Norms.Norms.Any(n => n.Actions.Any(a => a.Action == action)))
                errors.Add($"roles: no norm judges '{action}', so the disguise would cost nothing.");
        if (!(roles.RealStaffGainMultiplier >= 1))
            errors.Add("roles: realStaffGainMultiplier must be >= 1 (the real staff never watch a new colleague less closely).");
        ValidateDuty(config, roles, errors);

        var level = config.Level;
        var zones = level.Zones.Select(z => z.Id).ToHashSet();
        var spots = level.HidingSpots.Select(h => h.Id).ToHashSet();
        var npcs = new Dictionary<string, NpcConfig>();
        foreach (var npc in level.Npcs) npcs.TryAdd(npc.Id, npc); // duplicates are the level check's to report
        var norms = new Dictionary<string, NormConfig>();
        foreach (var norm in config.Norms.Norms) norms.TryAdd(norm.Id, norm);
        var ids = new HashSet<string>();
        var spotOwner = new Dictionary<string, string>();
        foreach (var role in roles.Roles)
        {
            var where = $"roles: role '{role.Id}'";
            if (string.IsNullOrWhiteSpace(role.Id) || !ids.Add(role.Id)) errors.Add($"{where} needs a unique id.");
            if (string.IsNullOrWhiteSpace(role.Name)) errors.Add($"{where} needs a name.");
            if (role.HomeZones.Count == 0) errors.Add($"{where} has no home zones.");
            foreach (var zone in role.HomeZones.Where(z => !zones.Contains(z))) errors.Add($"{where}: unknown home zone '{zone}'.");
            if (role.UniformSpots.Count == 0) errors.Add($"{where} has no uniform spot, so it can never be worn.");
            foreach (var spot in role.UniformSpots)
            {
                if (!spots.Contains(spot)) errors.Add($"{where}: uniform spot '{spot}' is not a hiding spot.");
                else if (!spotOwner.TryAdd(spot, role.Id) && spotOwner[spot] != role.Id)
                    errors.Add($"{where}: uniform spot '{spot}' already holds the uniform of '{spotOwner[spot]}'.");
            }

            foreach (var zone in role.Opens.Where(z => !role.HomeZones.Contains(z))) errors.Add($"{where}: opens '{zone}', which is not one of its home zones.");
            if (role.Opens.Count > 0)
            {
                var without = ObjectiveValidation.Create(config, role.Opens);
                foreach (var spot in level.HidingSpots.Where(h => role.UniformSpots.Contains(h.Id) && !without.IsReachable(new GridPos(h.X, h.Y))))
                    errors.Add($"{where}: uniform spot '{spot.Id}' can only be reached through what the uniform opens ({string.Join(", ", role.Opens)}).");
            }

            foreach (var staff in role.RealStaff)
            {
                if (!npcs.TryGetValue(staff, out var npc)) errors.Add($"{where}: unknown real staff NPC '{staff}'.");
                else if (npc.Contact) errors.Add($"{where}: the mission contact '{staff}' cannot be real staff.");
            }

            foreach (var requester in role.Requesters)
            {
                if (!npcs.TryGetValue(requester, out var npc)) errors.Add($"{where}: unknown requester NPC '{requester}'.");
                else if (npc.Contact) errors.Add($"{where}: the mission contact '{requester}' cannot ask the role for anything.");
                if (role.RealStaff.Contains(requester)) errors.Add($"{where}: '{requester}' is real staff and a requester — colleagues don't order from each other.");
            }

            if (role.Requesters.Count > 0 && roles.Duty is null)
                errors.Add($"{where} has requesters but roles.json has no duty block, so nobody would ever ask.");

            foreach (var o in role.Overrides)
            {
                var what = $"{where}: override of '{o.Norm}'/'{o.Action}'";
                if (!norms.TryGetValue(o.Norm, out var norm)) errors.Add($"{what}: unknown norm.");
                else if (!norm.Actions.Any(a => a.Action == o.Action))
                    errors.Add($"{what}: the norm does not judge that action, so there is nothing to override.");
                if (!(o.Score >= 0 && o.Score <= 1)) errors.Add(string.Create(CultureInfo.InvariantCulture, $"{what}: score ({o.Score}) must be 0..1."));
                foreach (var zone in o.Zones.Where(z => !role.HomeZones.Contains(z)))
                    errors.Add($"{what}: zone '{zone}' is not a home zone of the role (overrides never apply outside them).");
            }
        }
    }

    /// <summary>
    /// Duty timings that can work: a request that can be served (the serve range reaches past two bodies touching) and an
    /// ignored one that costs something (a norm judges it).
    /// </summary>
    private static void ValidateDuty(GameConfig config, RolesConfig roles, List<string> errors)
    {
        if (roles.Duty is not { } d) return;
        void Positive(string name, float value)
        {
            if (!(value > 0) || float.IsInfinity(value)) errors.Add(string.Create(CultureInfo.InvariantCulture, $"roles: duty.{name} ({value}) must be > 0."));
        }

        Positive("seconds", d.Seconds);
        Positive("requestRadius", d.RequestRadius);
        Positive("requestChancePerSecond", d.RequestChancePerSecond);
        Positive("serveSeconds", d.ServeSeconds);
        if (!(d.CooldownSeconds >= 0)) errors.Add("roles: duty.cooldownSeconds must be >= 0.");
        var touching = config.Balance.Player.Radius + config.Balance.Collision.NpcRadius;
        if (!(d.ServeRange > touching))
            errors.Add(string.Create(CultureInfo.InvariantCulture,
                $"roles: duty.serveRange ({d.ServeRange}) must be more than the player's and an NPC's radius together ({touching}), or nobody could ever be served."));
        if (roles.Roles.Any(r => r.Requesters.Count > 0) && !config.Norms.Norms.Any(n => n.Actions.Any(a => a.Action == ActionTypes.IgnoreDuty)))
            errors.Add($"roles: no norm judges '{ActionTypes.IgnoreDuty}', so leaving a request unserved would cost nothing.");
    }

    /// <summary>A layer's role values: sane numbers, and only for roles that exist (spots and staff are checked on the composed layer).</summary>
    private static void ValidateLayerRoles(GameConfig config, LayerRolesConfig layerRoles, string where, List<string> errors)
    {
        if (config.Roles is not { } roles)
        {
            errors.Add($"{where}: has role values but there is no roles.json.");
            return;
        }

        if (layerRoles.DutySeconds is { } seconds && !(seconds > 0)) errors.Add($"{where}: roles.dutySeconds must be > 0.");
        if (layerRoles.DutyCooldownSeconds is { } cooldown && !(cooldown >= 0)) errors.Add($"{where}: roles.dutyCooldownSeconds must be >= 0.");
        if (layerRoles.RealStaffGainMultiplier is { } staff && !(staff >= 1)) errors.Add($"{where}: roles.realStaffGainMultiplier must be >= 1.");
        if ((layerRoles.DutySeconds ?? layerRoles.DutyCooldownSeconds) is not null && roles.Duty is null)
            errors.Add($"{where}: sets duty times but roles.json has no duty block.");
        foreach (var id in layerRoles.UniformSpots.Keys.Concat(layerRoles.RealStaff.Keys).Where(id => roles.Roles.All(r => r.Id != id)))
            errors.Add($"{where}: roles: unknown role '{id}'.");
    }

    /// <summary>A hunter searches real spots from a tile it can look in from.</summary>
    private static void ValidateHunters(GameConfig config, List<string> errors)
    {
        foreach (var npc in config.Level.Npcs)
        foreach (var step in npc.Routine.Where(s => s.Inspect is not null))
        {
            if (config.Level.HidingSpots.FirstOrDefault(s => s.Id == step.Inspect) is not { } spot)
                errors.Add($"level: NPC '{npc.Id}' inspects unknown hiding spot '{step.Inspect}'.");
            else if (new GridPos(spot.X, spot.Y) is var at && (at == new GridPos(step.X, step.Y) || Vec2.Distance(at.Center, new GridPos(step.X, step.Y).Center) > config.Balance.Collision.InspectRange))
                errors.Add($"level: NPC '{npc.Id}' inspects '{step.Inspect}' from ({step.X},{step.Y}), which must be a tile beside it.");
        }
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

    /// <summary>The train's zones exist, its movements fit into every schedule, and its passengers keep their seats (nobody walks about on a train that is away).</summary>
    private static void ValidateTrain(GameConfig config, List<string> errors)
    {
        if (config.Mission.Train is not { } train) return;
        var map = new WorldMap(config.Level);
        foreach (var zone in new[] { train.Zone, train.PlatformZone }.Where(z => map.Zone(z) is null)) errors.Add($"mission: train uses unknown zone '{zone}'.");
        if (!(train.DoorSeconds > 0 && train.ArriveSeconds > train.DoorSeconds && train.LeaveSeconds > train.DoorSeconds))
            errors.Add("mission: train needs doorSeconds > 0, and arriveSeconds and leaveSeconds longer than that.");
        var schedules = config.Mission.Steps.Select(s => s.StartTrain).OfType<TrainScheduleConfig>().Select(s => (s.WaitSeconds, s.NextTrainSeconds))
            .Concat(config.Mission.Steps.Where(s => s.Objective.Type == CatchTrainObjective.TypeId).Select(s => (s.Objective.TrainWaitSeconds, s.Objective.NextTrainSeconds)));
        if (schedules.Any(s => s.Item1 <= train.ArriveSeconds || s.Item2 <= train.ArriveSeconds + train.LeaveSeconds))
            errors.Add("mission: the train must wait longer than arriveSeconds, and stay away longer than leaveSeconds + arriveSeconds.");
        foreach (var npc in config.Level.Npcs.Where(n => map.TileAt(new GridPos(n.X, n.Y)).ZoneId == train.Zone && n.Routine.Any(r => r.X != n.X || r.Y != n.Y)))
            errors.Add($"level: NPC '{npc.Id}' rides the train, so its routine must stay on its start tile.");
    }

    private static void ValidateMission(GameConfig config, ObjectiveRegistry objectives, ObjectiveValidation v, List<string> errors)
    {
        if (config.Mission.Steps.Count == 0) errors.Add("mission: no steps.");
        ValidateTrain(config, errors);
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
