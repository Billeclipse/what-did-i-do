# Progress

| Milestone | Status |
| --- | --- |
| M1 – Scaffold | ✅ done |
| M2 – World & judgment foundation | ✅ done |
| M3 – Norms, perception & suspicion | ✅ done |
| M4 – NPC hostility & hiding | ✅ done |
| M5 – Calm-down mini-games | ✅ done |
| M6 – Godot presentation | ✅ done |
| M7 – Balance & polish | ✅ done |
| S1 – Suspicion that real players feel | ✅ done |
| S2 – Noticing made readable | ✅ done |
| S3a – Dream layers | ✅ done |
| S3b – Verdict, carried down | ✅ done |
| R0 – Go-public prep (Roles update) | ✅ done |
| R1 – Roles core | ✅ done |
| R2 – Duties, real staff, layers | ✅ done |
| R3 – Role views | ✅ done |
| R4 – Noir presentation | replaced by the art update (`docs/design-art.md`) |
| G0 – Art spike (art update) | ✅ done |
| G1 – The world | ✅ done |
| G2 – The people (G2a) and world polish (G2b) | ✅ done |
| G3 – Signals and mood (dusk) | ✅ done |
| G4 – UI skin and declutter | ✅ done |
| P1 – Pressure | ✅ done |
| P2 – Distinct layers and hints | ✅ done |
| P2.1 – Fixes from playtest 4 | ✅ done |
| V1 – Train and ending | ✅ done |
| R5a – Title screen and options | ✅ done |
| R5b – Sound | ✅ done |
| M1 – Music | ✅ done |
| R6 – First alpha, 0.1.0 | ✅ prepared; publishing is the owner's step |

## M1 – Scaffold
- Solution `WhatDidIDo.sln` with `Wdid.Core`, `Wdid.Judgment`, two xUnit test projects and `Wdid.SimRunner`.
- Godot 4.7.2 .NET project in `godot/` referencing Core + Judgment; opens and imports headless.
- `godot/Tests/SmokeTest.tscn` loads `Main.tscn` and prints `SMOKE TEST PASSED`.
- First real test: `FixedStepClock` (the accumulator Godot will use to drive `World.Tick`).
- Godot **is** available in this environment (`godot` 4.7.2.stable.mono); all §6 checks run here.

Known issues: none.

## M2 – World & judgment foundation
- `Wdid.Judgment`: `ActionRecord`, `ActionLog` (append-only; window/actor/tag/type/zone queries with binary-searched windows),
  `IJudgmentRule<TContext>`, `JudgmentResult`, `Judge<TContext>` (Sum / Max / NoisyOr aggregation, `EvaluateLog` for after-the-fact verdicts).
- Core: JSON config records + loader (embedded or folder) + validator; tile map from ASCII; grid line of sight + vision cone; A*;
  `SplitMix64Random`; commands; event bus + event types; `WorldState` (JSON round-trip); `World` with the system pipeline
  (Input → Movement → NpcBehaviour → Mission); NPC routines; jump/elevation; interact/take/bend; mission steps + train schedule;
  `ScriptRunner` for JSON command scripts.
- Level "The Café Dream" (48×34): café with staff-only kitchen and restroom, street, park with pond/benches/bushes, station with
  ticket barrier, platform and train. 22 Projections with routines, 7 hiding spots, 3 items, 5 props.
- `tools/Wdid.SimRunner` replays scripts (`scripts/sneaky.json`, `scripts/chaotic.json`, `scripts/idle.json`) and prints a timeline.
- Tests: 13 judgment + 51 core (LOS/cone edge cases, A*, movement/jump, routines, mission flow, determinism over 10,000 ticks,
  serialization round-trip and resume, script runner, XML-doc and no-Godot-reference guards).

## M3 – Norms, perception & suspicion
- Norm evaluation wired in: every player action is judged by `Judge<DreamContext>` (six data-driven norms, step × zone weights);
  findings become `Anomaly`s with readable reasons ("Ran through a quiet café (×0.6)") and toast texts ("Someone saw you run").
- `PerceptionSystem` (vision cones + LOS, strength falls with distance), `SuspicionSystem` (sight or hearing, alertness, decay after
  a quiet delay, gossip only to NPCs who can see the source), `TensionSystem` (0..100).
- Tests: context matters (run in café step 1 vs train step 4), silent anomaly behind a wall = no suspicion, loud one is heard,
  alertness scaling, hidden player unseen, decay delay, gossip visibility, tension formula, norm reasons/weights/tags.

## M4 – NPC hostility & hiding
- Full state machine with hysteresis + minimum dwell; behaviours: routine, stare (Uneasy), follow at a distance (Suspicious),
  chase + push-back attacks (Hostile), search last known position and nearby hiding spots (Searching), back to routine (Calming).
- Hostile episodes, dream collapse + respawn at the step checkpoint, hiding spots (refused while a hostile NPC watches),
  being seen hiding is judged, searching NPCs can find and flush out the player.
- Tests: transitions in order, config thresholds, hysteresis band, no flicker, dwell time, hostile → searching → calming → friendly,
  hidden player unseen, hide refusal, attack push-back + pressure, searching finds/doesn't find, collapse + respawn.

## M5 – Calm-down mini-games
- `IMiniGame` + `MiniGameRegistry`; `BreatheGame`, `TotemGame`, `KickGame` (pure, seeded, serializable, with auto-players);
  `MiniGameSystem` (auto-start while hidden and unsettled, never the same game twice in a row); `CalmingEffect`.
- `ScriptRunner` `autoMiniGames` mode (win/lose) uses the games' own auto-players; `chaotic.json` then fled, hid, failed one game and won the rest (that role moved to `fail-minigame.json` on 2026-11-05).
- Tests: each game wins with correct input, loses with wrong input and on time; save/load mid-game; seeds; edge rules;
  registry; **failing = idling** (world comparison); no immediate repeats; success relief; enough successes → all Friendly;
  leaving aborts without a failure; active game survives world serialization.

## M6 – Godot presentation
- `GameRoot` drives the World from `_PhysicsProcess` with `FixedStepClock`; views: `TileLayer`, `LevelObjectsView` (spots, props,
  items, train), `ActorsView` (state colours, occlusion-aware cones, facing, "?"/"!" marks, interpolation), `CameraRig` (follow + sway),
  `DistortionLayer` (shader), `Hud` (mission, inventory, train timer, tension meter, hidden/hostile status, toasts),
  `MiniGameOverlay` (Breathe ring, Totem symbols, Kick bar), `SummaryView` (R to restart).
- Core: `LevelSummaryBuilder` (anomalies, noticed, strangest, top 3, hostile episodes, collapses, time hidden, mini-games, replay report).
- `SmokeTest.tscn` plays the full scenario through the real scene and checks 12 conditions; passes headless with no `ERROR:` lines.
- Visually checked under Xvfb (software OpenGL): map, cones, HUD, Breathe overlay and summary render as intended.

## M7 – Balance & polish
Tuned with SimRunner sweeps (seeds 1–5 and 7) against the plan's targets; the targets are now tests
(`ScriptedRunTests.Balance_*`), so future tuning that breaks them fails `dotnet test`.

| Scenario | First hostile | Hostile episodes | Collapses | Mission |
| --- | --- | --- | --- | --- |
| `chaotic.json` (careless: runs in the café, stands on a table, steals cake, raids the kitchen, bends a lamp, jumps the barrier) | **14.7 s** | 1 | 0 | complete in ~78–90 s on seeds 1/2/3/5/7 (hides twice, 3 wins / 1 failed game); see note on seed 4 |
| `sneaky.json` (careful: walks, waits for the chef to leave, runs only for the train) | never | **0** | 0 | complete in 39.4 s |
| `godot/Tests/smoke_script.json` (careful but spotted in the kitchen, hides, calms) | never | **0** | 0 | complete in ~39–43 s |

*Numbers above were re-measured after the collision follow-up below.* (Seed 4 of the careless script once ended in a
doorway stand-off with the chef; since the review fixes — kitchen back door, give-way for NPCs standing in doors — it finishes.)
| `run-through-cafe.json` (context demo) | never | 0 | 0 | — (4 NPCs Uneasy, calm again within ~20 s) |

Main changes (see `docs/decisions.md` for the reasoning): suspicion gain 0.6 → 0.45; continuous samples cheaper
(run 0.5 → 0.25, standing on furniture 0.45 → 0.3, lingering 0.3 → 0.25); being in the staff-only kitchen stronger
(enter 0.6 → 0.8, lurking 0.3 → 0.4); slower escalation (min. 1 s per state); weaker gossip (rate 0.15 → 0.08,
boost 2.5 → 2.0, new `gossipCeiling` 0.8 so second-hand suspicion fades with each hop); gentler attacks
(pressure 9 → 6, cooldown 1.2 → 1.6 s, hostile bonus 6 → 4, pressure decay 0.8 → 1.0/s).
Also fixed: `moveTo` issued in the same tick as leaving a hiding spot was dropped; staring at the mission contact
counted as lingering; the summary's top list repeated the same reason.

### Sample output — `dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json --quiet --every 5`
(regenerated after the collision follow-up)
```
== sneaky (seed 7) — A careful player: walks, orders, waits for the chef to leave the kitchen, slips out, runs only for the train.
  time   tick  step             anom  seen  tension  Fr Un Su Ho Se Ca  hidden
   5.0s    100  order_coffee        0     0      0.0  22  0  0  0  0  0  no
  10.0s    200  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  15.0s    300  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  20.0s    400  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  25.0s    500  find_briefcase      3     0      0.0  22  0  0  0  0  0  no
  30.0s    600  leave_quietly       5     0      0.0  22  0  0  0  0  0  no
  35.0s    700  catch_train         0     0      0.0  22  0  0  0  0  0  no
  39.4s    787  (complete)          0     0      0.0  22  0  0  0  0  0  no
  script: [0.0s] walk into the cafe and order
  script: [7.7s] wait at the counter until the chef comes out to chat
  script: [30.5s] now running is normal: run for the train
== end: t=39.4s, mission COMPLETE
   first hostile: never, hostile episodes: 0, collapses: 0, trains missed: 0
   anomalies: 8 (0 noticed), strangest: Walked into the staff-only kitchen (×0.8)
   hidden: 0.0s in 0 spot(s), mini-games won/failed: 0/0
   replay judgement: 8 findings, strongest: Walked into the staff-only kitchen (×0.8)
```

### Sample output — `... --seed 7 --script scripts/chaotic.json --every 5` (anomaly lines omitted)
```
== chaotic (seed 7) — A careless (not suicidal) player: runs around the cafe, stands on a table, steals cake, then flees and hides; later raids the kitchen in plain sight, bends a lamp, flees again and jumps the ticket barrier.
  time   tick  step             anom  seen  tension  Fr Un Su Ho Se Ca  hidden
   5.0s    100  order_coffee       10    29     14.2  19  3  0  0  0  0  no
       7.5s mission step completed: order_coffee
       7.5s mission step: Find the briefcase hidden in the staff-only kitchen.
  10.0s    200  find_briefcase      0     0     12.6  19  3  0  0  0  0  no
      14.7s THE DREAM TURNS HOSTILE
  15.0s    300  find_briefcase      9    20     31.3  18  2  1  1  0  0  no
  20.0s    400  find_briefcase     10    25     39.8  18  0  3  1  0  0  no
      24.1s player hides (bush_east)
      25.0s mini-game failed (breathe)
  25.0s    500  find_briefcase     10     2     35.0  17  1  3  0  1  0  yes
      29.8s mini-game won (totem)
  30.0s    600  find_briefcase      0     0     20.4  17  2  0  0  1  2  yes
  35.0s    700  find_briefcase      0     0     18.3  21  0  0  0  1  0  yes
      36.0s mini-game won (breathe)
      36.1s the dream calms down
      37.7s mini-game won (kick)
      39.1s player leaves hiding (bush_east)
  40.0s    800  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  45.0s    900  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  50.0s   1000  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  55.0s   1100  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
      59.2s mission step completed: find_briefcase
      59.2s mission step: Leave without drawing attention.
  60.0s   1200  leave_quietly       7     2      4.8  22  0  0  0  0  0  no
      61.8s mission step completed: leave_quietly
      61.8s a train arrived
      61.8s mission step: Catch the train before it departs!
  65.0s   1300  catch_train         5    12     10.6  21  1  0  0  0  0  no
      65.6s player hides (phone_booth)
  70.0s   1400  catch_train         1     2      7.5  21  1  0  0  0  0  yes
      71.4s mini-game won (breathe)
      72.5s player leaves hiding (phone_booth)
  75.0s   1500  catch_train         0     0      0.0  22  0  0  0  0  0  no
  80.0s   1600  catch_train         1     3      1.5  22  0  0  0  0  0  no
  85.0s   1700  catch_train         8    16     19.9  20  1  1  0  0  0  no
      85.5s mission step completed: catch_train
      85.5s mission step: Hand the briefcase to the man in the grey coat.
      85.7s mission step completed: hand_over
      85.7s MISSION COMPLETE
  85.7s   1714  (complete)          1     2     21.3  20  1  1  0  0  0  no
  script: [0.0s] run into the cafe and around it
  script: [7.5s] jump onto a table and stand on it
  script: [13.7s] steal the cake
  script: [14.7s] the cafe turns on you: flee to the far bush in the park and hide
  script: [24.2s] fumble the first calm-down game, then win until the town is friendly
  script: [39.1s] walk back and raid the kitchen while the chef watches
  script: [62.7s] bend a lamp post in front of everyone, then flee into the phone booth
  script: [72.5s] jump the ticket barrier and catch the train
== end: t=85.7s, mission COMPLETE
   first hostile: 14.7s, hostile episodes: 1, collapses: 0, trains missed: 0
   anomalies: 62 (46 noticed), strangest: Bent the lamp (×1.0)
   hidden: 21.9s in 2 spot(s), mini-games won/failed: 4/1
   replay judgement: 62 findings, strongest: Bent the lamp (×1.0)
```

## Follow-up — performance, exact cones, collision (2026-11-04)
- **Per-frame allocations removed** from the views: cone/triangle buffers, toast label pool (no `new Label`/`QueueFree` per
  toast), HUD texts rebuilt only on change (no LINQ, no interpolated strings per frame), cached fonts, prop indices, train
  rect, mini-game view (re-loaded only when the saved state changes, i.e. once per tick), cached stat strings without
  closures, cached `StringName` for the shader uniform (pushed only on change). No Tweens are used; the only StyleBoxFlat
  and ShaderMaterial are created once at start-up.
- **Soak test** `godot/Tests/SoakTest.tscn` (now part of `scripts/godot-check.sh`): ~7 simulated minutes of the chaotic
  script at 60 ticks/frame over 4 scene restarts. Result: **0 managed bytes per rendered frame** (567 measured frames, limit 256),
  node count back to baseline after teardown, 0 orphans, and no ERROR/FATAL/leak lines at shutdown. The check script now
  fails on any of those patterns for every Godot run (verified to catch Godot's real "ObjectDB instance was leaked" warning).
- **Exact vision cones:** `VisionConeBuilder` (Core) builds the visibility polygon with the same ray cast as perception
  (`LineOfSight.CastRay` shares the traversal with `IsClear`), from the eye position/facing the last perception pass used
  (`NpcState.EyePosition/EyeFacing`). Tests: agreement with `CanSee` on > 20,000 random points around every NPC (only points within
  0.01 tiles of the drawn edge or in the thin band where the arc is drawn as 2° chords are skipped), and with `SeesPlayer` for every
  NPC on every tick of a chaotic run; the builder allocates nothing after warm-up.
- **Collision:** bodies (player r = 0.3, NPCs r = 0.3) never overlap; NPCs never step into a tile another NPC stands in;
  hostile NPCs block the player's autopilot routes; blocked actors re-plan around occupied tiles; local steering lets bodies
  slide past each other; calm NPCs give way in 1-tile doors; respawn and hiding never place the player on someone.
  Tests: walking into people, people walking into you, two NPCs passing in a room, giving way in a door, hostile route blocking,
  respawn/hiding on occupied tiles, and a no-overlap invariant on every tick of scripted runs and 10,000 ticks of random commands.

## Review fixes — group A: softlocks (2026-11-04)
- Approach-tile helper for chase/follow/search (+ direct last step), search arrival rules, spot-of-last-sighting first;
  `PlayerPlacement.Settle` after jumps, hits, knock-back, respawn and hiding; tile-aware `FreeSpotNear`; kitchen back door via a
  service alley; standing NPCs give way in 1-tile doors; `attackRange` 0.85.
- New tests (`SoftlockTests`): last known position = the hiding spot (found with chance 1; no endless pushing with chance 0),
  hostile NPC reaches a player on a table without entering furniture, cancelled barrier jump leaves the player standing on it and
  able to walk off, settle out of water, tile-aware free spot, friendly/uneasy NPC in a door gives way (autopilot and by hand),
  no single tile cuts the kitchen off. The 10,000-tick random test now also asserts the player is never inside a blocked tile
  unless elevated on / jumping over a jumpable one, and never inside anything solid.
- The careless script now finishes on every swept seed (1–5, 7), including seed 4's former doorway stand-off.

## Review fixes — group B: mission safety (2026-11-04)
- Per-step checkpoint tiles in `mission_briefcase.json` (validated); late actions (hand-over, hiding) judged and perceived live;
  objective registry; much stricter validator; unknown JSON keys rejected.
- New tests: configured checkpoints and none in the kitchen, 15 validator cases (missing fields per objective type, train timings,
  unknown/handed-out items, non-contact give target, non-interactable target, unknown type, bad checkpoints, duplicate steps, unknown
  norm keys in steps and zones, threshold order, unreachable spot/item, unknown JSON key), registry behaviour, a late-recorded
  hand-over judged and noticed in the same tick, and live judgement == replay for the chaotic and smoke scripts.

## Playtest 1 — item 2: strange acts are now part of every step (2026-11-04)
- Queue patience at the counter, locked cabinet (pickpocket the chef's key from behind, or Bend it), chef always in the kitchen,
  train clock from step 3, single ticket gate with an inspector, discreet hand-over watched by passengers.
- Scripts rewritten for the new mission: `sneaky.json` (careful: queues, pickpockets from behind, back door, ticket, waits for
  `unseen`) finishes in 53 s with 0 hostile episodes on all seeds; `chaotic.json` bends the cabinet in front of the chef and jumps
  the barrier; `smoke_script.json` is spotted running in the café, hides and calms, then plays carefully.
- Tests: `MandatoryMechanicTests` (pickpocket behind vs in front, pocket follows owner, inspector can't be pushed but steps aside
  after the ticket, locked-cabinet hint) and new mission tests (locked cabinet + key, bend opens it, cutting the queue vs waiting,
  train already waiting in step 3).

## Playtest 1 — item 1: re-tuned for human play (2026-11-04)
| Scenario (seeds 1–5, 7) | First hostile | Hostile episodes | Mission |
| --- | --- | --- | --- |
| `human.json` (normal, not careful) | 18.5 s | **1** | complete in ~30 s |
| `sneaky.json` (careful) | never | **0** | complete in 53.6 s |
| `chaotic.json` (careless) | 10.1 s | 1–2 (one collapse) | complete in 50–80 s |
| `smoke_script.json` (spotted, hides, then careful) | never | 0 | complete in 80.6 s |
| `run-through-cafe.json` (runs and cuts the queue) | 7.9 s | 1 | — |
- Added wariness (repeated distinct acts), zone vision scales, watchers near the queue and the alley exit, `dodge_fare` at a 2-wide
  gate, auto-walk fixes; balance tests now assert the human/careful/careless targets.

## Scripted runs can't pass silently (2026-11-05)
- `ScriptRunner`: a timed-out wait fails the run (`Failed`) unless the step is `"optional": true` (logged as `skipped`); reaching
  the script's `maxSeconds` before the last step fails too. New wait `collapsed` (count). SimRunner exits with 1 on a failed
  script; every test that plays a repository script asserts it (`ShouldHaveNoRequiredTimeouts`); the Godot smoke and soak
  tests fail on it.
- `chaotic.json` now does what it is for — a careless player gets caught: no more flight to the bush or phone booth (on every
  seed the dream collapsed before the bush was reached, and the phone-booth hide was refused while the chef watched); it stays
  put with the cake until the collapse, then finishes carelessly from the checkpoint.
- New `fail-minigame.json`: spotted running in the café, hides in the restroom, fails one game on purpose, wins one, leaves.
  `FailMiniGameScenarioTests` (seeds 1–5, 7): the failure tick is identical to a twin run that just sat hidden (suspicion, moods,
  tension, pressure, player, mission, RNG), no collapse; after the win everyone's suspicion drops by the configured relief and
  the town is all Friendly again within 15 s. Checked by mutation: a +0.05 suspicion penalty on failure fails all six seeds.
- No balance or norm data changed.

| Scenario (seeds 1–5, 7) | First hostile | Hostile episodes | Collapses | Mission | Timeouts |
| --- | --- | --- | --- | --- | --- |
| `chaotic.json` | 10.1 s | 2 | 1 (at 18.6–18.9 s) | complete in 35.9–38.0 s | 0 (also seeds 6, 8–20) |
| `fail-minigame.json` | never | 0 | 0 | — (1 failed, 1 won; all Friendly by 12.9–17.1 s) | 0 |
| `human.json`, `sneaky.json`, `smoke_script.json`, `run-through-cafe.json`, `idle.json` | unchanged | | | | 0 |

Observation, not changed: the careless run now finishes faster (≈ 37 s) than the careful one (53.6 s) — the collapse respawns
the player at the step checkpoint, and the hostile chase then ends with the collapse. Worth a look in the next balance pass.

## A collapse never pays (2026-11-05)
Diagnosis first (scratch experiments, nothing committed): careless play was fast because it skips the careful route's
waits, not because of the respawn — but a collapse was a free reset: all suspicion and moods wiped in ~8.5 s of being hit
(hiding and calming took ~21 s), a cabinet bent open stayed open, a picked pocket's key fell onto the kitchen floor at its
config tile (bug), and the `leave_quietly` checkpoint sat beside the café's front door, 4 tiles from the goal instead of 14.
- **Step rewind:** the step start now snapshots props and items (`MissionState.CheckpointProps/CheckpointItems`) next to the
  inventory; a collapse restores them — a bent-open cabinet is locked again, a picked pocket is full again, items taken from
  the ground lie where they were. Changes from earlier steps are kept.
- **Residual suspicion:** new `tension.collapseResidualSuspicion` = 0.3 (validated ≥ 0 and below `states.hostileEnter`): every
  NPC keeps min(suspicion, 0.3) — the ones that were alarmed come back Uneasy — and wariness is kept, as before.
- **Checkpoint rule (validator):** a checkpoint must be at least as far (walking, A* moves) from its step's goal as where the
  step starts — the player start, then the nearest goal tile of the previous step. Objectives report their goal tiles
  (`IMissionObjective.GoalTiles`, default: unknown → rule skipped). It flagged three checkpoints, all moved:

  | Step | Old | Distance to goal | New | Distance | Careful player at step start |
  | --- | --- | --- | --- | --- | --- |
  | `find_briefcase` | (12,11) | 10.1 | (8,11) | 13.5 | (8,9): 12.7 |
  | `leave_quietly` | (6,12) | 4.0 | (12,2) | 15.2 | (17,3): 14.0 |
  | `hand_over` | (38,4) | 6.8 | (44,4) | 12.8 | (44,2): 12.0 |
- **Death-spiral guard:** new `scripts/caught-then-careful.json` (careless until the collapse, then the careful route) finishes
  on seeds 1–5, 7 with exactly one collapse and one hostile episode (`AfterOneCollapse_ACarefulPlayerStillFinishes_…`).
- Tests: `CollapseRewindTests` (key back in the chef's pocket and travelling with him — fails on the old code; cabinet
  re-locked while an earlier step's bent lamp stays bent; cake back where it lay; residual suspicion, moods and kept wariness;
  snapshot survives save/load), validator cases for the checkpoint rule and the residual range, updated collapse test.
- `chaotic.json` and the careless target are unchanged: it still finishes (it never used the teleport, cabinet or key).
  No other balance or norm value changed.

| Seeds 1–5, 7 | order | briefcase | leave | train | hand-over = total |
| --- | --- | --- | --- | --- | --- |
| `sneaky.json` (careful), all seeds | 14.3 | 35.0 | 40.1 | 49.8 | **53.6 s** (unchanged) |
| `human.json`, all seeds | 6.8 | 16.8 | 21.8 | 30.0 | **30.1 s** (unchanged, never collapses) |
| `chaotic.json` seeds 1–2 (collapse 18.6) | 7.5 | 24.0 | 27.1 | 37.6 | **37.9 s** (was 35.9) |
| `chaotic.json` seeds 3–5, 7 (collapse 18.9) | 7.5 | 24.1 | 28.9 | 37.7 | **38.0 s** (was 36.4–38.0) |
| `caught-then-careful.json`, all seeds | — | — | — | — | **53.6 s**, 1 collapse |

Still open (not part of this change): a hostile chef can stall forever beside the kitchen cabinet when his knock-back pushes
the player into the corner tile (18,1) — out of attack range, his direct step blocked by the cabinet, so no collapse and no
calming; auto-walk can't leave (by hand you can). Proposed as its own task.

## Playtest 2, step 1: recording real play (2026-11-07)
*Playtest 2: a real run (39 s, 17 strange acts, 9 noticed, the cabinet bent in front of 3 people) never turned anyone
hostile, over several runs — the re-tune fits `human.json`, not real players. First step: capture real play exactly.*
- **Recording (Core, `Wdid.Core.Recording`):** `CommandRecorder` (attached as `World.Recorder`, fed by `World.Enqueue`),
  `RunRecording` (format 1: seed, data version, recorded-at, `[{tick, command}]`, summary), `RunSummary` (final tick,
  SHA-256 of the serialized `WorldState`, step, counters), `ReplayRunner` (feeds commands back at their ticks, `Verify()`).
  `ICommand` is polymorphic JSON (`type`: move, run, moveTo, interact, take, jump, bend, hide, miniGame).
  `GameConfig.DataVersion` = hash of the four data files (line endings normalised).
- **Godot:** `GameRoot` attaches a recorder to every run (scripted ones too, so the soak test covers it) and writes
  `user://recordings/run-<date>_<time>.json` at mission end, on restart/quit (`_ExitTree`) and on **F9** (toast). Writing
  allocates, but only on those occasions; the soak test still measures **0 bytes per frame**.
- **SimRunner:** `--replay <file>` reproduces the run and checks it against the recorded summary (exit 1 on mismatch, 2 on
  other data); `--timeline` (with `--replay` or `--script`) prints per NPC every perceived act — who, what, weight,
  distance, perception strength, repeat bonus, gain, before → after — the decay and gossip between acts, peak vs the
  hostile threshold and state changes, then one row per act with its witnesses. Diagnostics only: `AnomalyNoticed` now
  carries gain, distance, repeat and resulting suspicion; `GossipSpread` events are published only when
  `World.Diagnostics` is on (SimRunner `--timeline`), never in the game.
- Tests: `RecordingTests` (every command type through the format; chaotic/fail-minigame/human recorded and replayed to the
  byte-identical state; diagnostics never change a run; gossip events off by default; a tampered recording is a mismatch;
  other data is refused; data version ignores line endings). The Godot smoke test now also replays the scene's own
  recording in a fresh world and requires an identical end state. Verified by hand: SimRunner replay of a recording → match
  (exit 0), with the jumps removed → mismatch listing step, counters and hash (exit 1), other data version → refused (exit 2).
- No balance, norm or mission values changed; every script still exits 0 on seeds 1–5, 7.

**Next:** waiting for 3–4 real recordings, then diagnosis only (gains, decay, peaks, witnesses, gossip vs `human.json`).

**Not done from playtest 1:** item 3 (three dream layers) and item 4 (noir look, closer camera) — stopped on request; no video recorded.

## S1 — suspicion that real players feel (2026-11-15)
*Playtest 2 (`playtests/2026-11-14`, four real runs): normal play — 21 acts — never turned anyone hostile (peak 0.45);
only a rude player (164 acts) or one pestering a single NPC (133) did. Diagnosis and the rejected candidates are in
`docs/decisions.md`.*
- **Witness shock** (`suspicion.shockSuspicion` 0.5, `shockMinWeight` 0.6, `shockMinStrength` 0.6): one heavy act an NPC
  clearly *sees* lifts that witness to at least 0.5 (Suspicious) at once. Hearing never shocks.
- **Alarm** (`alertRadius` 6, `alertShare` 0.5): a shocked witness alerts every NPC within 6 tiles that has a clear line
  to it: + half the witness's suspicion (never beyond the witness's own), +1 wariness. New event `AlarmRaised`;
  `AnomalyNoticed.Shocked`.
- **Fare-dodge fix:** one passage through the gates is one `dodge_fare`, even across both gate tiles (it was counted per
  tile: the careful run's single dodge took the gate guard to 0.62 instead of 0.26).
- **`--replay-loose` keeps working after a balance change:** `playtests/2026-11-14/data/` is a snapshot of the data the runs
  were recorded with (`RecordedData`); it is the reference a loose replay diverges from, and an exact `--replay` falls back
  to it. `LooseReplayStats` (Core) holds the numbers, shared by the SimRunner report and the tests. `--timeline` shows
  `SHOCK` and `alarmed by …` lines and an alarm total per NPC.
- **The four runs are balance tests** (`PlaytestBalanceTests`, loose replay, judged up to divergence):

| Run | Recorded (old balance) | Now, up to divergence | Diverges | Asserted |
| --- | --- | --- | --- | --- |
| normal (21 acts) | 0 hostile, peak 0.45 | **1** hostile episode (first 61.7 s), 0 collapses, 3 NPCs hostile, 7 ≥ suspicious | never (76.7 s, mission complete) | 1–2 episodes, 0 collapses |
| rude (164 acts) | 4 hostile, 3 collapses (2 and 1 in its first 76.8 s) | **2** episodes (first 25.1 s), 1 collapse, 8 NPCs hostile, 10 ≥ suspicious | at 76.8 s of 115 s (whole run: 3 episodes, 3 collapses) | ≥ 2 episodes, ≥ 4 NPCs hostile, ≥ 1 collapse, first < 45 s |
| one-person (133 acts) | 1 hostile | **1** episode (first 17.4 s), 0 collapses | never (160.2 s, mission complete) | ≥ 1, street_walker_1 hostile |
| careful (25 acts) | 0 hostile, peak 0.62 | **0**, peak 0.50, 2 NPCs ≥ suspicious | never (43.5 s, mission complete) | 0 hostile, 0 collapses, peak < 0.60 |

  In the normal run the kitchen entry (w 0.8, seen from 5 tiles) shocks one café customer, who alerts two neighbours;
  what they see next and the briefcase theft 5 s later tip those three over; the fare dodge shocks the gate guard and a
  waiting passenger (0.5, not hostile). The rude run was already hostile: up to its divergence it has the same episodes
  and collapse at the same times as the recording (25.0 s, 52.3 s, 58.1 s), so "several" is unchanged there, not raised;
  its later episodes (the recording has 4 in 115 s) lie past the divergence and cannot be judged.
- **Script targets stay green** on seeds 1–5, 7 (all exit 0, `ScriptedRunTests` untouched, `human.json` not edited).
  Against the old balance (seeds 1 and 7 compared): `human.json` turns hostile earlier (15.6 s, was 18.5 s) and finishes
  in 27.8 s (was 30.1 s); `chaotic.json` finishes up to 1 s earlier or later; the other four end identically.

| Script | First hostile | Hostile episodes | Collapses | Mission |
| --- | --- | --- | --- | --- |
| `chaotic.json` | 10.1 s | 2 | 1 | complete in 37.2–38.7 s |
| `human.json` | 15.6 s | 1 | 0 | complete in 27.8 s |
| `sneaky.json` | never | 0 | 0 | complete in 53.6 s |
| `caught-then-careful.json` | 10.1 s | 1 | 1 | complete in 53.6 s |
| `fail-minigame.json` | never | 0 | 0 | scenario ends at step 1 (12.9–17.1 s) |
| `run-through-cafe.json` | 7.9 s | 1 | 0 | — |

- Tests: `WitnessShockTests` (shock floor; light, glimpsed or only-heard acts don't shock; the floor never lowers; alarm
  reaches only NPCs in range with a clear line, never the contact, never above the witness; both switch off; a theft in
  plain sight through the whole pipeline), the gate passage in `MandatoryMechanicTests`, validator rules,
  `PlaytestBalanceTests`. `dotnet test`: 271 passing; `godot-check.sh`: smoke + 6-minute soak, 0 managed bytes per frame.
- **Known / open:** the careful run's fare dodge now leaves two NPCs Suspicious (0.50) — deliberate, it is a 0.7 act in
  front of the inspector — with 0.25 to spare below hostile. Low-weight outdoor acts (the one-person run's jumping and
  running in the street, w 0.07–0.25) stay low: that is a norms question, not a suspicion one. An alarm needs only a clear
  line to the witness, not the receiver's gaze. The old recordings replay *exactly* only against the snapshot, and the
  careful one not at all any more (its double-counted dodge is gone).

**Next:** play S1 for real (a third playtest) before touching the numbers again; S2 (making noticing readable) can show
`AnomalyNoticed.Shocked` and `AlarmRaised`.

## S2 — noticing made readable (2026-11-16)
*Players must feel being watched without reading toasts. Built on the S1 model: shocks and alarms are shown.*
- **Core: `NoticeReadout`** (`Wdid.Core.Simulation`), updated once per tick by `GameRoot.Step`: watchers (Projections that
  see the player; contacts never count) and the worst mood among them from the state; the *pulse* — tick, number of
  witnesses, shocked or not — and who alarmed whom from the tick's own events (`AnomalyNoticed`, `AlarmRaised`). Samples of
  one continuous act share a pulse (the suspicion system's own "same act" rule); it pulses again only when more see it or
  it shocks someone for the first time. Nothing new in `WorldState`, no data key: recordings, saves and the data version
  are untouched.
- **`AwarenessView`** (world space, over the actors): suspicion arc above every head (dark track, fill in the mood colour,
  white notch at `states.hostileEnter`), **?** when Suspicious and **!** when Hostile (the old "?" for Uneasy and "??" for
  Searching are gone — the arc says it), a throbbing ring around the player while watched (thicker with more watchers),
  an expanding ring on the player and on each witness when an act is noticed — yellow (1), orange (2–3), red (4+) — a wider
  white ring for a shock, white lines from a shocked witness to everyone it alarmed, and for pursuers that cannot see the
  player (Searching, or Hostile out of sight) a line to a crossed ring at their last known player position.
- **`WatchedVignette`** (screen edge): a glow in the watch colour while anyone sees the player (stronger with mood and
  number), flashing in the witness colour — white for a shock — when an act is noticed.
- **Zero per-frame allocations:** the soak test measures 0 managed bytes per frame with both views drawing (486 paused
  frames), and `NoticeReadout.Update` is asserted to allocate nothing over whole scripted runs.
- Tests: `NoticeReadoutTests` (8: watchers/worst mood/contacts, pulse start and witnesses, continuing samples, new act or
  pause, shock mid-act, alarm bookkeeping, and agreement with the events on every tick of `chaotic.json` and `human.json`).
  Smoke test: two new checks (the readout saw watchers and a noticed act; both views drew). `dotnet test`: 279 passing.
- **Screenshots tool:** new `s2_*` shots; use `--script scripts/human.json --speed 2`. Pictures are not committed (no
  binaries in the repo); `playtests/*-screenshots/` is ignored.
- No balance, norm or mission value changed; every script behaves exactly as after S1.
- **Known / open:** the indicators are untested on real players (playtest 3 should say whether the edge glow is too
  much while merely watched by friendly people — it is on almost all the time in the café). Hearing counts as noticing:
  an act only heard through a wall pulses too, without a visible witness cone. The soak test measures paused frames, so
  it covers the views' steady drawing but only catches a pulse when one happens to be running. The toasts are unchanged.

### S2 polish — after playing it (2026-11-16)
- **Screen-edge glow only when it means something:** while a watcher is Uneasy or worse, and for 1 s after a noticed act
  (`WatchedVignette.FlashSeconds`; the rings in the world still last 0.6 s). Friendly watchers show only the ring around the
  player, which is unchanged. This answers the open point above: in the café the glow never went out.
- **Suspicion arcs about twice the size** (radius 16 → 28 px, track 5 → 9, fill 3 → 6, longer notch, marks 18 → 22 pt above
  it) and **hidden at 0 suspicion** whatever the mood (a "?"/"!" still shows without an arc).
- **Vision cones of Friendly Projections that don't see the player fade to 30 %** of their opacity
  (`ActorsView.IdleConeOpacity`); a friendly cone that has the player in it, and every non-friendly cone, is as before.
- **Screenshots tool:** `s2_noticed_1`, `s2_noticed_2_3`, `s2_noticed_4plus`, `s2_shock` and `s2_alarm` are each taken from
  a different pulse, and the plain "noticed" ones never while an alarm's lines are still fading. Checked on
  `human.json` seed 7: five different files, pairwise SSIM 0.78–0.89 (yellow / orange / red edge and rings; white for
  shock and alarm). In every repository script a shock also raises an alarm, so `s2_shock` and `s2_alarm` are two
  different shocks and both show the white lines.
- Presentation only: no Core, data or test change. `dotnet test` 279 passing; smoke + soak green, 0 managed bytes per frame.

## S3a — dream layers (2026-11-17)
*Progression: the same level and mission, three layers deep; each layer is modifiers on the existing config.*
- **`layers.json`** (new, embedded like the other data; optional in a data folder so the playtest snapshot still loads):
  per layer `normWeightScale`, `suspicionGainScale`, `suspicionDecayScale`, `shockRadiusScale`, `alarmRadiusScale`,
  `visionRangeScale`, `visionAngleScale`, `tensionScale`, `distortion`, `paletteShift`, `collapsesToKick`, `extraWatchers`
  (full NPC entries). **`LayerComposer`** turns loaded data + layer number into the config that layer is played with;
  a layer without modifiers returns the loaded config itself, so layer 1 is the base balance bit for bit.

  | Layer | norms | gain | decay | shock r. | alarm r. | vision range / angle | tension | watchers | kick at collapse |
  | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
  | 1 The Café Dream | ×1 | ×1 | ×1 | ×1 | ×1 | ×1 / ×1 | ×1 | 25 (base) | never |
  | 2 The Dream Beneath | ×1.1 | ×1.2 | ×0.8 | ×1.1 | ×1.25 | ×1.1 / ×1.04 | ×1.15 | +2 = 27 (queue, platform) | 2nd |
  | 3 The Deep Dream | ×1.2 | ×1.4 | ×0.6 | ×1.25 | ×1.5 | ×1.2 / ×1.08 | ×1.3 | +4 = 29 (+ kitchen door, conductor) | 2nd |
- **Descent:** `DescendCommand` (Enter in the game, `descend` in scripts) once the mission is finished — a command, so the
  summary is read first and the descent is part of the recording. `LayerTransition` rebuilds the state in place: fresh
  player, Projections, items, props and mission under a new seed (derived from the run's RNG state and the layer); the
  clock, the action log, the run's counters and the layer history go on. Finishing the deepest layer publishes `DreamWon`.
- **Collapse:** the first in a stay rewinds the step as before; the collapse numbered `collapsesToKick` (2) also flags the
  kick, and the next tick starts one layer up with the mission from step one (`LayerChanged { KickedOut }`). Layer 1 never
  kicks (0, enforced). Collapses are counted per stay, not per run.
- **State / recordings:** `WorldState.Layer` (number, start tick, collapses at start, pending kick, history of stays). It
  is left out of the saved state while pristine, so runs that never left layer 1 — every recording made before layers —
  keep their state hash: `playtests/2026-11-14` normal / rude / one-person still replay exactly (now a test).
  `RunSummary.Layer`, `RunRecording.StartLayer`; `ReplayDivergence` also compares the layer. The data version now includes
  `layers.json` when present (the snapshot's version is unchanged).
- **Validator:** ids, names, positive scales, distortion 0..1, palette shift ±0.5, `collapsesToKick ≥ 0`; the first layer
  must be neutral and cannot kick; vision angle ≤ 179°, shock radius within sight; extra watchers may not be contacts or
  ticket inspectors nor stand on the player start, a checkpoint or a hiding spot; and every deeper layer is composed and
  run through the whole normal validation (walkable tiles, duplicate ids, routines, reachability, checkpoints).
- **Godot:** HUD line "Layer 2/3 · The Dream Beneath" under the tension meter; the distortion shader gained `depth` (constant
  wobble, slower sway, slight desaturation, vignette) and `hue_shift` (palette rotation), both from the layer and faded
  in over about a second — strongly saturated colours (the mood colours, arcs and rings of S2) keep their hue, only the
  muted world palette turns; the summary panel grew (its last line no longer overflows); the summary names the layer and offers Enter (deeper) / R (start over), or announces the bottom
  of the dream; toasts for descending, being thrown out and winning. The views follow the new town (cones for new
  Projections, readout rebuilt, held keys re-sent). Still 0 managed bytes per frame.
- **SimRunner:** `--layer N`, `DESCENT` / `THROWN OUT` lines, and one line per stay at the end (`LayerReport`, shared
  with the tests and the summary screen). `ScriptRunner`: `descend`, wait `layer`, `Done`, and it stops when thrown out.
- **Layer 1 is unchanged:** no existing test, script or balance value was edited; every repository script ends in the
  byte-identical state with and without `layers.json` (`LayerOne_IsTheGameWithoutLayers`); all scripts exit 0 on seeds
  1–5, 7; the four playtest balance tests pass as they were.

**Per layer, each script started in that layer** (`--layer N`, seeds 1–5 and 7; the numbers do not vary with the seed):

| Script | Layer 1 | Layer 2 | Layer 3 |
| --- | --- | --- | --- |
| careful (`careful-layers.json`, one run through all three) | never hostile, 0 episodes, **53.5 s** | never, 0, **80.5 s** | never, 0, **53.1 s** |
| `human.json` | first hostile 15.6 s, 1 episode, 0 collapses, **27.8 s** | first hostile **9.6 s**, 1 episode, 1 collapse; not finished as scripted | first hostile **9.6 s**, 2 episodes, **thrown out at 18.4 s** |
| `chaotic.json` | first hostile 10.1 s, 2 episodes, 1 collapse, **37.2–38.7 s** | first hostile **4.5 s**, 2 episodes, **thrown out at 19.2 s** | first hostile **3.5 s**, 2 episodes, **thrown out at 46.3 s** |

  The careful run is 187.3 s in total with 36 strange acts, none noticed. Its route changes with depth: in layer 2 the
  station guard sees the train from the hall (range ×1.1), so the hand-over moves to the far side of the contact and waits
  longer for an unseen moment (hence 80.5 s); in layer 3 a waiter watches the kitchen through its front door, so the key is
  taken while the chef is at the stove and the cabinet opened from beside the back door. The plain `sneaky.json` route
  fails below layer 1 (layer 2: the hand-over is seen; layer 3: the waiter is shocked by the pickpocketing, the alarm turns
  the chef round, hostile at 36.3 s, collapse).
- Tests (+42, `tests/Wdid.Core.Tests/Layers`): composer (scales, norm weights, no stacking, layer 1 is the same instance),
  descent, seeds, winning, kick rules and their configuration, state round-trip and resume in layer 3, stays report,
  the validator rules, data version, script and readout across a layer change, the careful run on all swept seeds, layer 1
  = no layers on 7 script/seed pairs, human hostile sooner per layer, careless thrown out of layers 2 and 3, recording and
  exact replay through three layers and from a deeper start, old playtest recordings still exact. `dotnet test`: 321
  passing. Smoke test: 6 new checks (descends through the scene, bigger town, HUD, look) and its recording replays with
  the descent.
- **Known / open:** the deeper layers are untested on real players. The human and careless scripts are linear and cannot
  adapt after a collapse, so "not finished as scripted" in layer 2 says the script broke, not that the layer cannot be
  finished. Cutting the queue (weight 0.6 × 1.1) in front of the queue watcher is enough to turn layer 2 hostile at
  9.6 s — steep next to layer 1's 15.6 s; a playtest should say whether layer 2 needs to be gentler. A new seed changes
  little by itself: the routines are deterministic, the RNG only decides searches and mini-games. Layer 3 has 29
  Projections, above the plan's 15–25 for the base level. `--timeline` covers only the last layer stayed in. The look was
  checked once on a real display (Screenshots tool, `--layer 1` and `--layer 3`, OpenGL on Windows), not on other GPUs.

## S3b — the dream's verdict, carried down (2026-11-17)
*The reward for careful play: every layer ends with a verdict, and the verdict shapes the next layer.*
- **`verdicts.json`** (new): rules over the stay's action log — each noticed sample 0.01, each hostile episode 0.25, each
  collapse 0.3, summed — and four tiers: *The dream barely noticed you* (< 0.05), *found you curious* (< 0.4), *grew wary
  of you* (< 0.75), *found you disturbing*. Judged with `Judge.EvaluateLog` over the stay's tick window.
- **`Wdid.Judgment`** (still game-agnostic): `ActionMatchRule<TContext>`, `VerdictTier`, `VerdictScale` (score → tier,
  mean for an overall verdict), `Verdict`. Core: `DreamVerdict` (config → judge + scale), `VerdictWindow`.
- **Carry** (`verdictCarry` in `layers.json`, keyed by tier; composed into the next layer like the layer's own modifiers):

  | Verdict on the layer above | Next layer starts with | Gain | Watchers |
  | --- | --- | --- | --- |
  | unnoticed | 0 suspicion | ×0.85 | −1 (layer 2: platform watcher, layer 3: kitchen-door waiter stay away) |
  | curious | — | ×1 | ±0 |
  | wary | 0.08 suspicion (tension ≈ 6) | ×1.1 | ±0 |
  | disturbing | 0.15 suspicion (tension ≈ 11) | ×1.2 | +1 reserve (layer 2: kitchen-door waiter, layer 3: alley stranger) |

  Thrown out → nothing carries; nothing carries into layer 1. The tier is saved (`LayerState.Carry`), each finished stay
  keeps its verdict (`LayerVisit`); recordings store a tool's start carry (`RunRecording.StartCarry`).
- **Screens:** the end-of-layer screen opens with the verdict and one line on what it does below ("Below: one watcher
  fewer, suspicion grows 15 % slower."); after layer 3 the final screen lists every layer's verdict ("The way down") and
  the overall verdict (mean score of all stays). SimRunner prints the verdict per stay and the overall one; `--carry tier`.
- **Validator:** rules (ids, action, score > 0), tiers (≥ 2, rising, last open, bounds in (0, 1]), carry (known tiers,
  gain > 0, start suspicion below `suspiciousEnter`, enough extra / reserve watchers per layer) and **a worse verdict may
  never start the next layer easier** (start suspicion, gain and watchers must not fall along the tiers). Each layer is
  validated with its reserve watchers.

**Verdicts on the existing play (layer 1):**

| Play | Score | Verdict |
| --- | --- | --- |
| `sneaky.json`, `careful-layers.json` (each layer) | 0.00 | barely noticed |
| real careful run (playtest 2, loose replay) | 0.17 | curious |
| `smoke_script.json` (spotted, hides, recovers) | 0.36 | curious |
| real normal run / `human.json` | 0.54 / 0.55 | wary |
| `chaotic.json`, `caught-then-careful.json`, real rude and one-person runs | 1.00 | disturbing |

**Careful play pays off over three layers — the same play under each history** (`--layer N --carry tier`, seed 7; every
number is the same on seeds 1 and 7):

| Play, layer | after *unnoticed* | after *curious* | after *wary* | after *disturbing* |
| --- | --- | --- | --- | --- |
| `sneaky.json` (layer-1 careful route, not adapted), layer 2 | done 83.5 s, 0 hostile, unnoticed | done, 0 hostile, unnoticed | done, 0 hostile, unnoticed | **hostile at 36.3 s, not finished**, curious |
| `sneaky.json`, layer 3 | **done 83.5 s, 0 hostile**, unnoticed (0.01) | hostile 36.3 s, 1 collapse, wary | same | hostile 34.5 s, 1 collapse, 15 noticed, disturbing |
| `smoke_script.json` (spotted, recovers), layer 2 | done 106.5 s, **0 hostile**, wary (0.42) | same | **hostile at 5.0 s, 1 collapse**, 140.8 s, disturbing | hostile 4.5 s, 2 episodes, not finished |
| `smoke_script.json`, layer 3 | done, 1 episode, 0 collapses, wary (0.71) | 2 episodes, 1 collapse, disturbing | same | **thrown out at 79.8 s** |

  The careful descent (`careful-layers.json`, seeds 1–5, 7): three times *barely noticed*, so layers 2 and 3 are played
  with one watcher fewer (26 and 28 Projections) and ×0.85 suspicion gain; overall verdict *barely noticed*; times
  unchanged (53.5 / 80.5 / 53.1 s) — the route was already unseen. The route as played on the surface still works in
  layer 3 *only* after clean verdicts (the waiter it would shock is the one who stays away). A test (`AWorseHistory_
  NeverMakesTheSamePlayGoBetter`) asserts on both scripts in layers 2 and 3 that hostile episodes, collapses and the
  verdict's score never fall along the tiers.

  Careless play under the history it earns (layer 1 gives `human.json` *wary* and `chaotic.json` *disturbing*):
  `human.json` in layer 2 after *wary*: hostile at 9.6 s, 2 episodes, 1 collapse, not finished as scripted (was 1 episode
  without a carry); in layer 3 after *disturbing*: thrown out at 18.4 s. `chaotic.json` in layer 3 after *disturbing*:
  hostile at 3.0 s, thrown out at 14.4 s (46.3 s without a carry). **Artifact:** `chaotic.json` in layer 2 after
  *disturbing* finishes (48.7 s, 1 collapse) where every milder history throws it out at ~19–21 s — the town catches it
  sooner (hostile 3.5 s, collapse 8.2 s instead of 9.4 s), and that early collapse satisfies the script's "stay with the
  cake until the dream collapses" wait, so it skips the beat that brings the second collapse. A linear script, not a
  reward; not asserted by any test.
- Tests: Judgment +11 (`VerdictTests`: rule, tag/property, tier bounds, invalid scales, verdict over a log window,
  overall mean); Core +35 (`VerdictCarryTests`: tiers of every script and three real runs, verdict per stay only, no
  verdict data, clean / bad / middle carry, carry on descent but not when thrown out, save/load and replay under a carry,
  the careful descent on all swept seeds, careful route in layer 3, worse history never better, recovering player,
  validator cases, data version). `dotnet test`: 356 + 24 passing. Smoke test: 2 new checks (verdict and "Below:" on the
  screen; the descent carried that verdict). Final screen checked on a display (`careful-layers.json` via the
  Screenshots tool, which now plays descending scripts through every layer).
- **Known / open:** verdict and carry numbers are tuned on scripts and the four playtest-2 runs, not on players who know
  about layers. The middle tier (*curious*) changes nothing below — on purpose, but the player is told so ("nothing
  changes"). The overall verdict is a mean, so a careful descent with one bad layer reads *curious*/*wary*. Being thrown
  out wipes the grudge as well as the reward. Watchers dropped by a clean verdict are always the last listed, not chosen.

## S3 follow-up — recovery guards (2026-11-25)
*S3's tests proved a worse history is never easier; nothing proved it is still winnable.*
- **`RecoveryGuardTests`** (both on the route of `careful-layers.json`, sliced at its "LAYER n" notes):
  - careful play finishes layer 3 without being thrown out after *curious* and after *wary* (seeds 1, 7);
  - caught once in layer 1 (`caught-then-careful.json`), then the careful route down: exactly one collapse and a
    *disturbing* verdict in layer 1, layer 2 finished without a second collapse, never thrown out, dream won
    (seeds 1–5, 7).
- **Measured** (no tuning; seeds 1–5 and 7 alike unless noted): the careful route in layer 3 after *curious* or *wary*
  is identical to after *unnoticed* — 53.1 s, nobody hostile. In layer 2 after *disturbing*: hostile once, no collapse.
  Caught once in layer 1: layer 2 hostile once at 36.3 s, 0 collapses, finished in 89.1 s (106.5 s on seeds 5 and 7),
  verdict *curious* (score 0.36); layer 3 clean in 53.1 s; overall *wary* (0.45). It recovers, no spiral.
- **The script had to become tolerant, not the seeds skipped:** after *disturbing* layer 2 has the kitchen-door waiter,
  who sees the pocket-pick; the chef then shoves the player around the hand-over spot for ~30 s and the single
  hand-over attempt missed, after which every later step fell out of step. New script option **`"unless": "<wait
  condition>"`** skips a step whose goal already holds; the careful route's hand-over is now three attempts, each skipped
  once the mission is complete. The careful descent itself is unchanged (53.5 / 80.5 / 53.1 s, nothing skipped).
- **How strong the guards are** (checked by mutating `verdictCarry`, then restored): *wary* at start suspicion 0.3
  (already uneasy) with one extra watcher fails the layer-3 guard on both seeds. A much faster suspicion gain (×1.8) with
  start 0.18 does **not** — the careful route is never seen, so gain cannot reach it. The caught-once guard still passed
  with *disturbing* at start 0.35: it guards against a second collapse, not against layer 2 merely getting harsher.
- Tests: +10 guards and 1 `unless` unit test. `dotnet test`: 367 + 24 passing.
- **Still open:** these are scripts that know the safe route. Whether a person notices the waiter by the kitchen door in
  layer 3 before he catches them is a readability question for playtest 3 (`playtests/2026-11-25/`); if not, make him
  readable (S2 style) rather than soften layer 3.
- **Follow-up (2026-11-26): skipped steps are reported.** A run of steps skipped by their `unless` used to pass silently,
  so a report could not tell a first-try hand-over from one that needed a retry. Now each run prints one line, e.g.
  `[53.6s] already missionComplete: skipped 4 steps` (one line per run and reason, not per step). The careful descent
  prints two such lines per layer: attempts 2 and 3 were not needed. Log text only; no state, recording or data change.

## Chase stall in the kitchen corner (2026-11-05)
Found while asking why collapses are cheap. Repro (every seed): `human.json` with its kitchen part replaced by moveTo (17,2),
`bend`, `interact`, then standing still. The chef turns hostile at ~18 s, knocks the player into (18,1) (wall north/east,
the cabinet (18,2) south) and from ~22 s stands at (17.69, 1.9999) forever: tension settles at 35.7 (no collapse), he stays
hostile at suspicion 1.0 (no calming), and the player's auto-walk out never arrives.
- **Cause:** the approach planner ran while the player was still near the west edge of (18,1), so the chef's own tile (17,1) —
  he stood on its very southern edge — was "within attack range": empty path, close the last gap directly. The knock-back then
  carried the player deeper into the same tile (no re-plan: same target tile), and the straight step clipped the cabinet's
  corner and stopped dead every tick. Auto-walk: the only way out of (18,1) is (17,1), and hostile NPC tiles always block plans.
- **Fixes (Core only, no data changed):** the direct chase step slides along walls/furniture one axis at a time; a direct step
  that makes no progress while out of attack range for `blockedRepathSeconds` re-plans (walk to the centre of the current tile,
  or — already there — another approach tile; `NpcState.DirectStuckSeconds`); auto-walk plans past a hostile NPC standing in
  open floor when there is no other route (never through one plugging a 1-tile chokepoint).
- **Repro now:** the chef reaches the corner and hits every 1.6 s from 18.4 s; the dream collapses at 41.5 s (seed 7).
- **Tests** (`SoftlockTests`): the corner case on a tiny map (fails before: no attack ever), the un-wedge rule, and auto-walk
  past an open-floor hostile but not through a plugged door — all three fail on the old code. Each of slide and re-plan alone
  makes the corner test pass (checked by disabling the slide).
- All scripts exit 0 in SimRunner on seeds 1–5, 7; `dotnet test` and `godot-check.sh` green. Output is byte-identical to before
  for every script except the two where café chasers corner the player on a table, who now slide round the table's corner:
  `chaotic.json` keeps first hostile (10.1 s), episodes (2) and collapses (1), collapses at 18.9 s on every seed (was 18.6–18.9)
  and completes in 36.8–39.1 s (was 37.9–38.0); `caught-then-careful.json` only collapses at 18.9 s on seeds 1–2 too (was 18.6),
  completion unchanged (53.6 s).
- **Seen, not changed:** path-mode NPC steps head straight for the next node's centre without a tile check, so an NPC starting
  off-centre (after a direct step, slide or give-way) could clip a furniture corner on its first path step.

## R0 — go-public prep (2026-12-10)
*First milestone of the Roles update (`docs/GDD-roles.md`, now committed). Nothing in code or data changed.*
- **Audit of the working tree and the whole history** (every commit on every local branch, `origin` has `main` and
  `claude/dazzling-babbage-t1uvn2`): no API keys, tokens, passwords, private keys, connection strings, `.env` or
  credential files; no local paths (`C:\Users\…`, `/home/…`), URLs, IPs or phone numbers in any file; no binaries
  (largest blob: a 113 KB playtest recording; 335 paths ever, all text). Playtest recordings hold only a seed, data hash,
  `recordedAt` timestamp and commands. Commit messages contain no private data.
- **Not clean — commit metadata:** author emails are public once the repo is. 18 commits carry the email configured in
  this checkout's git identity, 2 (GitHub web merges) the owner's full name and a second personal email; the remaining
  commits are by `Claude <noreply@anthropic.com>`. Fixing that means rewriting history and force-pushing (or accepting
  it); left to the owner, nothing rewritten. The local branch `prototype/suspicion-fixes` was never pushed.
- **`LICENSE`:** MIT for the code (holder: the GitHub account name). Dependencies are compatible: Godot (MIT), xUnit
  (Apache-2.0), FluentAssertions pinned to 6.12.0 (Apache-2.0).
- **Rule wording:** `CLAUDE.md` / `AGENTS.md` / `docs/plan.md` §0 now say "code-drawn visuals only, no binary art"
  (procedural audio included) instead of "placeholder visuals only".
- **README:** public demo front (pitch, GIF placeholder, controls table, how it plays, build from source, status and
  roadmap, license) above a "For developers" part that keeps every earlier section.

**Next:** R1 — roles core.

## R1 — roles core (2026-12-11)
*Second milestone of the Roles update (`docs/GDD-roles.md` §7). Acceptance criteria touched: 3 (exposure), 6 (no
regressions), 8 (determinism and round-trip).*
- **Data:** new optional `roles.json` — `changeSeconds` 1.5, `knownDisguiseGainMultiplier` 2.0 and two roles. **Waiter:**
  uniform in the café restroom; home zones café, queue, kitchen, restroom; normal there: entering/being in the kitchen,
  cutting the queue, taking unpocketed things in the café, hovering around people. **Conductor:** uniform behind the
  station kiosk; home zones station hall, gates, platform, train; normal there: `dodge_fare`, walking against the crowd,
  hovering; the hand-over weighs 0.2 instead of 0.6. `norms.json` gains the `disguise` norm: `change_clothes` 0.8,
  `out_of_role_zone` 0.3. Real staff are listed (used from R2). The level is unchanged.
- **Core:** `ChangeRoleCommand` (`changeRole`); `RoleChanging` in the hiding stage (request → 1.5 s → done; leaving,
  being forced out or a collapse cancels); `PlayerState.RoleId / ChangingTo / ChangeRemaining`,
  `NpcState.KnowsDisguise`, `MissionState.CheckpointRoleId`; `RoleChanged` event. Every act records the worn role;
  `DreamContext.Role` + `RoleScore` let `NormRule` apply overrides; `NormEvaluationSystem` judges twice while a role is
  worn (`Anomaly.Score` as seen, `PlainScore` as the player's own); `SuspicionSystem.WeightFor` gives knowers the own
  weight ×2 and skips acts that weigh 0 to an NPC. The change is seen through cover (`PerceptionSystem.SightOfPlace`):
  witnesses get a 0.8 act (a clear view shocks to ≥ 0.5) and know the disguise. The summary counts a role-normal act only
  if a knower noticed it. Validator: roles refer to real zones, hiding spots, NPCs and judged norm actions; one role
  per uniform spot; numbers in range; a norm must judge both role acts.
- **Godot:** **E while hidden** sends `changeRole` (feedback is the toast; role views come in R3).
- **No regressions (criterion 6):** all 8 scripts × seeds 1–5, 7 (48 runs, all exit 0) and the four 2026-11-14 replays,
  exact and loose, print **byte-identical** output at the previous commit and now (normal, one-person and rude replay
  exactly; careful still mismatches as it has since S1's fare-dodge fix). Role fields are left out of saves while
  unused, so state hashes are unchanged; `PlaytestBalanceTests` and `ScriptedRunTests` untouched and green.
- **Tests (37 new, `tests/Wdid.Core.Tests/Roles`):** change takes exactly 30 ticks, taking off, cancel on leaving,
  no uniform / not hidden / no roles; changing in view → `KnowsDisguise`, shock ≥ 0.5, only actual witnesses (an alarm
  spreads suspicion, not knowledge); unseen change costs nothing; knower gains exactly ×2, role-normal acts are nothing
  to the fooled and their own weight ×2 to the knower, a heavy role-normal act shocks only the knower, no ×2 without a
  role; through the pipeline a cook in the kitchen is noticed only by the NPC that saw the change; out-of-zone 0.3;
  default overrides (home zones only, tag and zone filters, unknown role = player); replayed judgement = live;
  validator rules and data version; JSON round-trip with a role, a knower and a change in progress, continuation after
  load, same seed + commands = same state, stable `changeRole` name, collapse puts back the step-start role.
  `dotnet test`: 428 passing; `godot-check.sh`: smoke + 6-minute soak, 0 managed bytes per frame, 0 orphan nodes.
- **Known / open:** no visuals yet (R3); duties, real-staff multipliers, per-layer uniform spots and the role balance
  targets (criteria 1, 2, 7) are R2. "Sitting" acts don't exist, so the GDD's newly-strange entries are not in the data.

**Next:** R2 — duties, real staff, layers.

## R2 — duties, real staff, layers (2026-12-11)
*Third milestone of the Roles update (`docs/GDD-roles.md` §7). Acceptance criteria met: 1, 2, 4, 5, 7; 6 and 8 stay
green.*
- **Data:** `roles.json` gains `realStaffGainMultiplier` 1.5, a `duty` block (`seconds` 8, `cooldownSeconds` 20,
  `requestRadius` 4, `requestChancePerSecond` 1.0, `serveRange` 1.2, `serveSeconds` 1) and per role `requesters` (the
  café guests for the waiter; passengers, platform waiters and commuters for the conductor). `norms.json` gains the
  `duty` norm: `ignore_duty` 0.4 ("Left {target} waiting"). `layers.json` gets a `roles` block in layers 2 and 3: duty
  6 / 4 s, cooldown 15 / 10 s, staff ×1.75 / ×2.0, uniforms at `phone_booth` + `platform_crowd` (layer 2) and
  `bush_center` + `phone_booth` (layer 3), extra real staff: the kitchen-door watcher (waiter, 2 and 3) and the layer-3
  conductor. No existing balance value changed.
- **Core:** `RoleDuties` (run at the start of the NPC-behaviour stage; the pipeline order is unchanged) raises a request
  (`DutyRequested`, a `duty_request` world record), counts it down, serves it (`serve_duty`, `DutyClosed`) or records
  `ignore_duty` tagged `staff_notice` with the requester on the act. `InputSystem` serves on E within reach (after the
  contact); `MovementSystem` holds the player still while serving; a collapse clears the request.
  `SuspicionSystem.PerceptionOf`: the requester always perceives the ignored duty at full strength; real staff of the
  worn role see it in range and line of sight in any direction. `WeightFor`: real staff ×`realStaffGainMultiplier`, on
  top of a knower's ×2. `LayerComposer.ComposeRoles` replaces the layer's duty times, staff multiplier and uniform spots
  and adds its real staff; `IsNeutral` includes "no roles block". Validator: duty numbers, `serveRange` beyond touching
  distance, requesters known / not the contact / not real staff, a norm must judge `ignore_duty`, layer role values
  only for known roles and only with `roles.json`, composed layers re-checked. `PlayerState` duty fields are left out
  of saves while unused. The summary counts roles worn and duties served / missed (SimRunner prints it when used).
- **Recordings** store `build` (the git commit from the assembly's informational version); a failed exact `--replay`
  prints `recorded on build X, running Y` (or "an unknown build" for older recordings).
- **Scripts:** `careful-role.json`, `chaotic-role.json`, `careful-role-layers.json`; new script features
  `changeRole`, `autoDuties serve|off`, `wait role`, `wait unwatched` (path look-ahead) — see README.
- **Results** (seeds 1 / 2 / 3 / 4 / 5 / 7):

  | Run | 1 | 2 | 3 | 4 | 5 | 7 |
  | --- | --- | --- | --- | --- | --- | --- |
  | careful-role, layer 1 done (s), 0 hostile, duties 1/0 | 36.7 | 38.2 | 36.3 | 38.5 | 36.5 | 36.8 |
  | chaotic-role, first hostile (s), 1 episode, 0 collapses, 1 duty ignored | 19.5 | 19.3 | 19.5 | 19.4 | 19.5 | 17.6 |
  | careful-role-layers, hostile episodes total (dream won) | 0 | 0 | 0 | 0 | 0 | 0 |
  | careful-role-layers, layer 1 / 2 / 3 (s) | 36.7 / 80.5 / 95.9 | 38.2 / 80.5 / 95.9 | 36.3 / 80.5 / 95.9 | 38.5 / 80.5 / 95.9 | 36.5 / 80.5 / 95.9 | 36.8 / 80.5 / 95.9 |

  For comparison the careful player without a role (`sneaky.json`) finishes layer 1 in 53.6 s: the waiter saves about
  15–17 s. careful-role lands slightly under the 38–42 s aim (all ≤ 42 s); see decisions for why more duty pressure
  would not move it. The three-layer route's verdict is "curious" (0.12–0.13) in every layer.
- **No regressions (criterion 6):** the 8 existing scripts × seeds 1–5, 7 (48 runs) print byte-identical output before
  and after R2; the four 2026-11-14 replays too, except the data-version line of the loose replays and the new build line
  on careful.json's exact replay (which mismatches since S1, as before). `PlaytestBalanceTests` unchanged and green.
- **Tests (new: `DutyTests`, `RealStaffTests`, `DutyConfigTests`, `RoleBalanceTests`, 3 in `RecordingTests`):** a request
  is raised; unserved → `ignore_duty` after exactly 8 / 6 / 4 s in layers 1–3 (criterion 4); serving takes 1 s standing
  still, isn't strange, starts the cooldown; E out of reach serves nobody; one request at a time and none during the
  cooldown; no request outside home zones, without a role or from a knower; the requester always perceives; a collapse
  clears; without duties no random number is drawn; staff multiplier 1.5 / 1.75 / 2.0 by layer (criterion 5), fooled by
  role-normal acts, ×2 × 1.5 for a knowing colleague, staff notice an ignored duty facing away (guests and hidden players
  not); layer data (spots, staff, cooldowns, layer 1 unchanged); validator rules; JSON round-trip of an open request and
  of serving, continuation after load, same seed + commands = same state, duty keys absent while unused (criterion 8);
  summary counts; build id stored, old recordings parse, mismatch text; criteria 1, 2, 7 on all six seeds.
  `dotnet test`: 482 passing; `godot-check.sh`: smoke + 6-minute soak, 0 managed bytes per frame.
- **Known / open:** no role or duty visuals yet (R3: the request shows only as a toast and in SimRunner). Duties of the
  conductor are untested by a script (the scripted routes wear the waiter).

**Next:** R3 — role views (uniforms, role badge, duty indicator, "knows" icon, verdict lines).

## R3 — role views (2026-12-11)
*Fourth milestone of the Roles update (`docs/GDD-roles.md` §7). Acceptance criteria touched: 6 (no regressions), 9 (0
bytes per frame in the soak), 11 is the human gate (the playtest after this milestone).*
- **Core (read model only):** `RoleReadout` (next to `NoticeReadout`, updated once per tick from the state and the tick's
  `DutyRequested` / `DutyClosed` / `RoleChanged` events, nothing added to `WorldState`): worn role, change in progress
  (0 → 1 and the uniform spot), open request (requester, time left, share left, age), serving progress, how the last
  request ended, real staff of which role (rebuilt when a layer replaces the town or the composed config).
- **Godot:** `UniformPainter` (apron for the waiter, navy cap with a gold brim for the conductor, an armband for any other
  role) on the player and on real staff; `RoleView` — faint uniform at every uniform spot, the 1.5 s change as a ring
  filling at the spot (the role going on in the middle, struck through when taking off), a flash when it completes, the
  duty marker above the requester (bell in a countdown ring that empties with the duty time, a ring pulse when raised and
  every 1.6 s with the bell swinging; red under 35 % left, green while serving), a green tick / red cross when the request
  ends, an eye above every NPC with `KnowsDisguise`; `RoleBadge` in the HUD under the layer line (uniform, role name,
  "serve in N s (E)"). Toasts for a change somebody saw and a guest left waiting. Summary: "Roles worn: … · duties: N
  served, M missed"; the final screen adds the role and duties to each layer's line. Help line mentions change / serve.
- **Soak:** `SoakTest` takes several `--script`s in turn; `godot-check.sh` passes `chaotic.json`, `chaotic-role.json`
  and `conductor-role.json`, and the soak fails if a role script ran but no measured frame showed the role views.
  Result: 6.7 min in 9 runs, 540 measured frames, **worst 0 managed bytes/frame**, role views on screen in 189 of them;
  nodes back to baseline, 0 orphans. Smoke test: new check that the role view drew and no badge shows without a role.
- **Scripts (from the R2 review, data/scripts only, no balance change):** `careful-routed.json` — sneaky's café route
  (queue, alley, chef's pocket from behind) with careful-role's station routing and hand-over timing; `conductor-role.json`
  — the café as careful-routed, then the conductor's uniform behind the station kiosk, ticket shown, passengers served,
  hand-over (0.2 as conductor). Both in `RoleBalanceTests` on the six seeds.

  | Seed | 1 | 2 | 3 | 4 | 5 | 7 |
  | --- | --- | --- | --- | --- | --- | --- |
  | careful-role, layer 1 (s), 0 hostile | 36.7 | 38.2 | 36.3 | 38.5 | 36.5 | 36.8 |
  | careful-routed (no role), layer 1 (s), 0 hostile | 52.3 | 52.3 | 52.3 | 52.3 | 52.3 | 52.3 |
  | role saves (s) | 15.6 | 14.1 | 16.0 | 13.8 | 15.8 | 15.5 |
  | conductor-role, layer 1 (s), 0 hostile, duties served/missed 1/0 | 60.4 | 60.4 | 60.7 | 60.4 | 60.9 | 60.9 |

  The same routing without the apron is only 1.3 s faster than `sneaky.json` (53.6 s): the waiter's 14–16 s come from the
  role (no queue, the kitchen's front door), not from the station routing.
- **Finding (fixed in the R3 follow-up below):** in layer 1 the conductor's uniform spot `kiosk_back` (31,8) is always in
  view of the traveller `platform_waiter_1` standing at (30,4) and looking through the see-through barrier, so the change
  can never be unseen (`wait unwatched` timed out on every seed). `conductor-role.json` therefore changes in sight of her:
  she knows (eye), the change is a 0.8 act, and walking through the gate without a ticket in front of a knower turns the
  dream hostile — so the route shows the ticket anyway. The conductor's main shortcut (`dodge_fare` 0) is unusable on the
  surface as the data stands.
- **No regressions:** all 11 scripts × seeds 1–5, 7 (66 runs) print byte-identical SimRunner output at R2 and now
  (`careful-routed` and `conductor-role` are new). `dotnet test`: 502 passing (20 new: 8 `RoleReadoutTests`, 12 in
  `RoleBalanceTests`); `godot-check.sh` green.
- **Screenshots** (`Screenshots.tscn` with the three role scripts, seed 7; not committed): `r3_change_progress`,
  `r3_uniforms_waiter`, `r3_uniforms_conductor`, `r3_duty_bell`, `r3_duty_urgent`, `r3_duty_serving`, `r3_duty_served`,
  `r3_duty_ignored`, `r3_badge_duty`, `r3_knows_eye`, `r3_summary_roles` — close-ups (region around the element, doubled).
- **Known / open:** the bell is visual only (sound in R5). The HUD badge sits over the map's top-right corner, so a
  requester standing there is drawn under it. Readability gate 11 is the human playtest that follows this milestone.

**Next:** playtest gate (2–3 recorded runs with roles), then R4 — noir presentation.

## R3 follow-up — conductor uniform spot, badge placement (2026-12-11)
- **Layer-1 conductor uniform moved from `kiosk_back` to `phone_booth`** (`roles.json`; layers 2 and 3 already set their own
  spots and are unchanged). No hiding spot in the station zones is ever unwatched: `kiosk_back` is always in view of the
  platform traveller, `platform_crowd` (beyond the gate) of the ticket inspector and a traveller (checked every 0.25 s over
  the first 120 s on seed 7). The phone booth, at the end of the alley where the station door is, was unwatched about 80 %
  of that time. Tests naming the old spot updated.
- **`conductor-role.json` rerouted:** after the back door, change unseen in the phone booth (`wait unwatched`), then
  straight through the gate without a ticket (the role's free pass: recorded, noticed by nobody), serve, hand over (0.2).
  The test now also demands an unseen change, no ticket check and an unnoticed `dodge_fare`.

  | Seed | 1 | 2 | 3 | 4 | 5 | 7 |
  | --- | --- | --- | --- | --- | --- | --- |
  | conductor-role, layer 1 (s) | 55.7 | 55.5 | 55.5 | 55.4 | 55.8 | 55.5 |
  | hostile episodes | 0 | 0 | 0 | 0 | 0 | 0 |
  | duties served / missed | 1/0 | 1/0 | 1/0 | 1/0 | 1/0 | 1/0 |

  (Was 60.4–60.9 s with the ticket shown.) The only acts anyone noticed (seeds 3 and 5) are 0.1 runs along the platform after
  the train arrives.
- **Role badge never sits on anyone:** three places on the right edge (under the layer line, the middle, above the help
  line); it leaves its place as soon as an actor or the marks above their head would be under it, for the first free one,
  and stays while its place is free. Screenshots `r3_badge_moved_slot1/2`.
- **Verify:** the 12 other scripts × 6 seeds print byte-identical SimRunner output to R3; `dotnet test` 502 passing;
  `godot-check.sh` green, soak worst 0 managed bytes/frame (513 measured frames, 162 with role views and the badge).
  The data version changes (roles.json), as with any data edit.

## G0 — art spike (2026-12-15)
The art update (`docs/design-art.md`, which replaces R4) starts with a spike only: no game scene, view or Core file changed.
- **Packs** fetched from Kenney's OpenGameArt uploads into a folder outside the repo: Roguelike Modern
  City, Roguelike Indoor, Roguelike Characters, RPG Urban Pack; Emotes Pack, Pixel UI pack and Kenney Fonts copied from Stop
  Playing GOD!'s source folder. The four sheets the spike draws are in `godot/assets/` with their licences (0.14 MB);
  `docs/credits.md` lists them.
- **`docs/art-inventory.md`:** every design-art A3 row → sheet index, status and fill. Findings: no apron or peaked cap in
  any pack (uniforms stay code-drawn), only 6 modern bodies (URB) for 25+ people (palette shader in G2), no plain water
  centre, train, rails, turnstile, clock, briefcase, key or newspaper; café and kitchen furniture complete. The City zip
  swaps its two sheet names.
- **`godot/Tests/ArtSpike.tscn`** (dev tool, needs a display): plays `chaotic-role.json` seed 7 to t = 13.6 s (waiter
  role, two uneasy Projections near), renders that state with the packs and the game's own `AwarenessView`/`RoleView`:
  option A (dusk, cones as light) and B (daylight) at 1280×720 and 1920×1080 with integer 2×, plus 3× at 1080p and a
  Roguelike-Characters comparison → `docs/screenshots/art-spike/` (7 PNGs).
- **Recommendation** (`docs/decisions.md`, G0): world = Roguelike City + Indoor, people = RPG Urban Pack walkers; option A
  tuned in G3 (max-blend light mask, dim ≥ 0.55), B as the fallback; zoom = integer `floor(height / 360)` (2× at 720p, 3× at
  1080p) with a fit overview on Tab.
- **Rule change:** CLAUDE.md / AGENTS.md / plan §0 now allow CC0 art with licences and credits (design-art A6).
- **Verify:** `dotnet test` 502 passing; all 13 SimRunner scripts × seeds 1–5, 7 print byte-identical output to the previous
  commit (78 of 78); `godot-check.sh` green, soak worst 0 managed bytes/frame (513 measured frames).

**Decided:** option A, dusk, with max-blended capped cone light, a 40–50 % ambient floor and outlined people (owner, 2026-12-15); zoom `floor(height / 360)`, Tab = whole map.

**Next:** G1 — the world.

## G1 — the world (2026-12-15)
The map is drawn with the CC0 packs; people, signals and the UI stay as they were (G2–G4). Core untouched.
- **`SpriteCatalog`** (`godot/Scripts/SpriteCatalog.cs`) maps every floor, wall, door, piece of furniture, prop and hiding
  spot to its sprite; **`TileLayer`** draws the static map once with it, **`LevelObjectsView`** the changing things.
- **Walls** show a brick or stone façade only on their south face and a roof (red over the café block, grey elsewhere)
  everywhere else; **doors** are front-view sprites, or an open door seen from above in a north–south wall.
- **Floors** by zone from the centre tiles of the paver sets (no dot grid); **kitchen fittings** on its north wall;
  **counter** with rounded ends; **cabinet** with a brass padlock, or open and empty; pond with a code-drawn centre.
- **Train** (`TrainPainter`): two blue carriages with windows, yellow doors and stripe and a cab; without it, gravel,
  sleepers and rails; a yellow safety line along the platform edge.
- **Camera:** integer art zoom `floor(height / 360)` (2× at 720p, 3× at 1080p), follows the player, an axis the view covers
  whole is centred; **hold Tab** for the whole map. Nearest filtering and 2D snapping in `project.godot`.
- **Screenshots** (`godot/Tests/WorldShots.tscn`, dev tool): café, kitchen (cabinet open), station, platform with and
  without the train, Tab overview, at 1280×720 and 1920×1080 → `docs/screenshots/g1/` (12 PNGs).
- **Assets:** unchanged, the same four sheets (0.17 MB, licences + credits from G0).
- **Verify:** `dotnet test` 502 passing; all 13 SimRunner scripts × seeds 1–5, 7 byte-identical to the previous commit
  (78 of 78); `godot-check.sh` green, soak worst 0 managed bytes/frame (513 measured frames; a first run showed 96 from
  `Input.IsActionPressed` with a string, now a cached `StringName`); the S2/R3 close-ups (`Screenshots.tscn`,
  `chaotic-role.json`) still show every ring, arc, bell, uniform and badge on the new floors.

**Next:** G2 — the people.

## G2a — the people (2026-12-15)
People are pixel art now; mood stays on the S2/R3 marks. Core untouched.
- **`PeopleView`**: the player and all Projections as RPG Urban Pack walkers, four directions, walk frames only while
  moving (from the Core positions), sorted by depth.
- **`people.gdshader`**: hair and clothes per Projection from its id (six bodies, eight hair and eight clothes colours),
  skin and outline untouched; staff in work colours, the contact in a grey coat.
- **Player**: own colours, white outline, soft glow. **Uniforms** fitted to the bodies: apron, three-quarter-view cap.
- **Screenshots** (`WorldShots.tscn --set g2`): café crowd, kitchen with the chef, station with the ticket inspector,
  player as waiter and as conductor, Tab overview, at 720p and 1080p → `docs/screenshots/g2/`.
- **Verify:** `dotnet test` 502 passing; 13 SimRunner scripts × seeds 1–5, 7 byte-identical (78 of 78); `godot-check.sh`
  green, soak worst 0 managed bytes/frame (513 frames). Assets unchanged (0.17 MB).

**Next:** G2b — world polish.

## G2b — world polish (2026-12-15)
- The building between café and station has a framed flat roof with vents and hatches and a glass shop front on the
  street; the park has gravel paths from the hedge gaps, a ring round the pond, flower beds and a tree line on its
  border (`ParkDecor`, planned from the map).
- Screenshots: `docs/screenshots/g2b/` (overview at 720p and 1080p, the building at 1080p).
- **Verify:** `dotnet test` 502 passing; Core, tools and scripts unchanged since G2a's 78-of-78 byte-identical SimRunner
  check; `godot-check.sh` green, soak worst 0 managed bytes/frame.

## G3 — signals and mood (2026-12-21)
- **Dream at dusk (option A):** `DuskLayer` sits between the map and the people. The Projections' cones (the sim's own
  polygons) are drawn as light into a mask viewport that follows the camera, dimmest first, so overlaps take the brighter
  cone (a max, no burn-out); `dusk.gdshader` lights the map with max(layer ambient, light), capped at 95 %.
- **Per-layer mood:** layer 1 warm, layer 2 cold blue, layer 3 grey with its reds kept; every ambient ≥ 45 % brightness,
  so walls, furniture, doors and the counter always read. The tint fades over ~1 s on a layer change; the deeper-layer
  distortion (wobble, hue shift, vignette) runs on top unchanged.
- **People above the dark:** every Projection has a soft pale outline; the player keeps the white outline and gets a pink
  ground ring and a pink chevron above the head (a colour nothing else uses).
- **Signals:** Emotes Pack balloons for "?" (recoloured to the Suspicious orange) and "!" (its own red); the suspicion
  arc's empty track is pale so it shows on the dark map; the searcher's line to the last known spot is outlined and
  stronger. Floor zone labels and the counter's "ORDER" text are gone (signs are G4).
- Screenshots: `docs/screenshots/g3/` (layers 1/2/3 at the same moment and spot, café crowd with the player, a shock with
  alarm, a hostile chase; each at 720p and 1080p).
- **Verify:** `dotnet test` 502 passing; Core, tools and scripts unchanged (so every SimRunner output is byte-identical);
  `godot-check.sh` green (new smoke checks: the cones drew into the light mask, the dusk turned to layer 2's blue), soak
  worst 0 managed bytes/frame. `godot/assets/` 0.18 MB.

## G4 — UI skin and declutter (2026-12-21)
- **Pixel UI skin (`UiSkin`):** every panel is the Pixel UI pack's "space" 9-slice darkened to the dusk's navy, bars and
  sign plates its inlay; KenPixel for titles and numbers ("DREAM TENSION 12", role name, verdict title, mini-game title
  and numbers), the default font for running text.
- **HUD layout:** mission panel top left; Dream Tension and the layer line in a panel bottom right (the top-right corner,
  where the train runs, is free); the hostile/hidden status centred just above the bottom panels; toasts in a framed
  panel bottom left, at most three, older ones dimmer, which moves under the mission panel while the player is under it.
  The role badge's places are top right, middle right and above the dream panel.
- **Verdict screen** sized to its text, title in KenPixel, the dream's verdict in its own warm colour; **mini-games** in
  the same frame with their numbers on an inlay strip.
- **Signs** (`SignsView`, above the dusk, below the people): "ORDER" on the counter, "STAFF ONLY" over the café's kitchen
  door, "STATION" over the hall's street entrance, all found from the level.
- **Declutter:** a "?"/"!" balloon only when a Projection turns Suspicious or Hostile, fading out within 2 s; at most three
  at once (most suspicious first, nearest breaking ties), never two in one spot; suspicion arcs shrink to 72 % where
  heads crowd.
- **Edge glow** mixed 45 % with the layer's dusk tone (no yellow-green over layer 2's blue), 36 px instead of 56, softer.
- Screenshots: `docs/screenshots/g4/` (HUD in play, toasts, a mini-game, the verdict, the hostile chase in the kitchen
  door, layer 2 watched; each at 720p and 1080p).
- **Verify:** `dotnet test` 502 passing; Core, tools and scripts unchanged (SimRunner outputs byte-identical);
  `godot-check.sh` green (new smoke check: the three signs), soak worst 0 managed bytes/frame. `godot/assets/` 0.22 MB.

**Next:** the art update is complete (G0–G4); R5 (procedural audio) and R6 (release) from `docs/GDD-roles.md`.

## P1 — Pressure (2026-12-22)
Playtest 3 (`playtests/2026-12-22`, archived with its data): far too easy, ignoring a chase was the fastest way to play.
- **Sprint:** 4 s of breath, 6 s to recover; once winded, no running or jumping until it is full. A breath bar sits under
  Dream Tension.
- **Chase speed per layer:** 4.6 / 5.0 / 5.4 tiles/s; the validator keeps every layer between walking (3) and running (6).
- **Hostile dream:** no mission step completes; the status line says so. What was taken meanwhile counts once it is calm.
- **Collapse:** 1.5 s blackout, every Projection back where it was when the step began, and in layer 1 the second collapse
  starts the layer over. The blackout has one empty centred line (`DistortionLayer.BlackoutLine`) for P2.
- **Targets (seeds 1–5 and 7):** `speedrun.json` finishes no layer: two collapses and out, in every layer. Under playtest
  3's data the same script finishes layer 1 in 14.0 s. `careful-layers` and `careful-role-layers` finish all three layers
  with 0 hostile episodes.
- **Softlocks:** 120 random runs of 5 min over the three layers (a throwaway probe): 197 hostile episodes, median 19 s,
  longest 104 s, none stuck, no overlapping bodies.
- **Recovering from a bad name:** after a collapse in layer 1, layer 2 can still be finished without another, but only by
  hiding after the theft, and on some seeds by running on to a second hiding place.
- **Scripts changed:** `chaotic`, `human` and `chaotic-role` now flee to the phone booth and calm the dream (they used to
  finish steps while hostile); `chaotic`, `caught-then-careful` and `chaotic-role` pause for breath.
- **Old tests changed:**
  - `PlaytestBalanceTests`, `VerdictCarryTests.RealPlaytestRuns…`: replay the old keys without the pressure rules.
  - `DreamLayerTests.TheFirstLayer_NeverThrowsAnyoneOut` → `TheFirstLayer_StartsOver_OnTheSecondCollapse`.
  - `LayerDataTests.TheFirstLayer_MustBeTheBaseBalance…`: may set `collapsesToKick`, may not set `chaseSpeed`.
  - `VerdictCarryTests.TheSameCarefulRoute_InLayerThree…`: the caught run may finish later (the town goes back to its
    places); it must be judged "disturbing". Two scores may tie at the end of the scale.
  - `RecoveryGuardTests.CaughtOnce…`: the player hides after each theft; waiting to be unseen at the hand-over may run out.
  - `VisionConeBuilderTests…DuringARun`: skips the blackout. Tests that force two collapses wait out the blackout between.
- **Verify:** `dotnet test` 528 passing; script sweep on seeds 1–5 and 7 without a failed wait; Godot smoke (new checks: breath
  bar, hostile line, blackout) and 6 min soak green, worst 0 managed bytes/frame.

**Next:** P2 — hints (the blackout line).

## P2 — Distinct layers and hints (2026-12-22)
Design rule: never explain a mechanic up front. The player tries, loses, and the dream gives a hint.
- **Layer 1 has pressure:** a Bend within 3 tiles shocks by ear. `natural.json` (loose) turns hostile at 53 s in layer 1;
  the careful runs, scripted and real, stay at 0 hostile.
- **Layer 2:** the cabinet resists Bend (it shudders in a violet ring, loudly, and holds); the chef's key is needed, and
  the chef mostly watches the café. The guard and the commuter look at the train less.
- **Layer 3:** the station guard, the man checking his watch and the waiter by the kitchen door hunt. They carry lanterns,
  walk between zones and search the restroom, the phone booth, the kiosk and the platform crowd. The cabinet resists here too.
- **Hints:** six causes with three lines each (`hints.json`), one per loss in the blackout, 3.5 s or any key after 1.5 s.
- **Feedback:** while hostile, hiding places within 8 tiles get a pulsing ring and an arrow; H too far from one says so;
  a wrong uniform key press gets a clear answer and the uniforms pulse. The help line names the basic keys only.
- **Careful play, seconds per layer (seeds 1–5 and 7, 0 hostile):**

  | | Layer 1 | Layer 2 | Layer 3 |
  | --- | --- | --- | --- |
  | without a uniform | 55 | 65 | 65 |
  | with a uniform | 38–41 | 53 | 53 |

  Layer 2's hand-over step takes 9 s without a uniform and at most 5 s with one (it was 29 s).
- **Other targets:** `speedrun.json` is thrown out of every layer on every seed. After a collapse in layer 1, layer 2 is
  finished with one hiding place (the phone booth).
- **Softlocks:** 36 random runs (a throwaway probe: 4 min of random keys, then 4 min left alone), 12 per layer: the dream
  always calmed, everyone completed their rounds and the player could still reach the counter.
- **Scripts changed:** `careful-layers` picks the chef's pocket at the stove in layer 2 (as in layer 3);
  `careful-role-layers` picks it behind the watching chef in layer 3 (as in layer 2).
- **Old tests changed:**
  - `WitnessShockTests`: the generic heavy act is a theft now; Bend has its own test.
  - `VerdictCarryTests.TheSameCarefulRoute_InLayerThree…`: the unadapted route is noticed after "curious" but no longer
    caught (the waiter at the door leaves on his rounds); after "disturbing" it is thrown out.
  - `RecoveryGuardTests.CaughtOnce…`: one hiding place instead of two.
  - `RoleChangeTests`: a refused change is `UniformRefused`, not `HintShown`. `PressureTests`: the silent blackout.
- Screenshots: `docs/screenshots/p2/` (a hint per step, marked hiding places, a refused change, the cabinet, the hunters;
  720p and 1080p). The losses and the chase near the booth are staged, not played.
- **Verify:** `dotnet test` 588 passing; every script on seeds 1–5 and 7 without a failed wait; Godot smoke (new checks: the
  hint in the blackout, a marked hiding place) and 6 min soak green, worst 0 managed bytes/frame.

## P2.1 — Fixes from playtest 4 (2026-12-22)
Playtest 4 (`playtests/2026-12-22b`, archived with its data): 856 s, 9 hostile episodes, 7 collapses, thrown out of layer 2
three times. No chase, suspicion or sprint number changed.
- **Stuck mission (P1 bug):** "leave" counted only in the street, so calming down beyond it left the step unfinishable from
  where the player was. It now counts anywhere outside the café building with the briefcase. Ordering had the same trap (an
  order during a chase was lost); the step now asks for the coffee in hand. The other steps were already safe. Tests calm
  the dream down in every zone and go on forwards from there.
- **Layer 2's conductor uniform** hangs in the park's eastern bush, before the gate (was: the platform crowd, always
  watched). Validator: no uniform behind what it opens. Test: every uniform has unwatched moments, in every layer.
- **Loss screen:** what turned the dream, below it a hint. Ten causes with two lines each; new: no ticket, cut queue, wrong
  uniform, and a general one, so no loss goes without a hint.
- **Hostile panel:** no longer says what to do, and moves away when a marked hiding place lies under it.
- **Repeats:** E at the counter with a coffee in hand does nothing; a uniform out of place counts once per zone and stay;
  H is ignored for 0.5 s after hiding.
- **H too far from a hiding place** marks the nearest one for 2 s, also while calm. "It will not bend" cannot be pushed out
  by newer toasts for 3 s.
- **Goal arrow** at the screen edge when the current goal is off screen (`EdgeMarker`); it also points to a marked hiding
  place that is off screen.
- **Targets (seeds 1–5 and 7):** careful routes 0 hostile in every layer (55 / 65 / 65 s without a uniform, 38–41 / 53 / 53 s
  with one); `speedrun.json` finishes no layer; 36 random runs (the throwaway probe of P2) without a softlock.
- **Scripts changed:** those that leave by the alley walk on into the street before they run for the train, as before; the
  step now completes in the alley already.
- **Old tests changed:**
  - `HintTests`: two lines per cause, never silent; the old silence is kept for old hint data.
  - `RealStaffTests`: the uniform's new place. `ConfigValidatorTests`: the first and third objective changed type or fields.
  - `RecoveryGuardTests.CaughtOnce…`: waits 0.5 s before leaving a hiding place.
  - `PlaytestBalanceTests.CarefulPlay…`: may differ from the recording in the mission step (the alley counts), nothing else.
- Screenshots: `docs/screenshots/p2.1/` (720p and 1080p). The acts are real, the losses and the chase's place are staged.
- **Verify:** `dotnet test` 626 passing; every script on seeds 1–5 and 7 without a failed wait; playtests 3 and 4 replay
  exactly; Godot smoke (new checks: both loss lines, the pointed-out spot, the panel, the kept toast, the arrow) and 6 min
  soak green, worst 0 managed bytes/frame.

## V1 — Train and ending (2026-12-22)
Playtest 5 (`playtests/2026-12-22c`, archived with its data) won the dream in 342 s; its replay is now a test. The balance
is frozen: no chase, suspicion, sprint or layer number changed.
- **The train comes and goes.** It rolls out of a tunnel at the east end, brakes and opens its doors (2.5 s), and closes
  them and pulls away (2 s), with warm light on the platform as it comes in. It stands still exactly when the simulation
  says it is there; the arrival eats into the wait before it, so no boarding time changed. The first train starts at its
  event: from the cabinet to the platform nobody can be faster than its 2.5 s (tested with the shortest path at a run).
- **Its passengers belong to it.** Two passengers (not three) and the man in the grey coat are out of the world
  (`WorldState.Riding`) while there is no train: they see, hear and block nothing. Rule `train` in the mission's data,
  off without it, so old recordings replay exactly.
- **Nobody is driven over.** Whoever is on the rails when a train comes in, or in one that closes its doors, is set down
  on the platform: a short hop and a line that says why (`SetDown`).
- **Ending** (`EndingView`, 8 s, any key skips after 2 s): the train pulls out with the player on board, the picture breaks
  into blocks that drift up through the colours and names of layers 3, 2 and 1 into morning, "YOU WOKE UP".
- **Final screen:** the verdict as a stamp, a title (nine in `titles.json`, the first that fits the log), a card per layer,
  the next goal. The screen after layers 1 and 2 has a smaller stamp and one card. The numbers are behind **N** on both.
- **Best results** per layer and overall in `user://records.json`, "New best" where one fell. A missing, cut off or damaged file
  starts empty, and a copy of it is kept (`records.broken.json`).
- **Loss screen:** only E, Space or Enter close it; the hint is about the act named above it (`fitsLoss`, `onlyActKeysClose` in
  `hints.json`, off by default).
- **For sound (R5):** `TrainArriving`, `TrainDoorsMoved(Open)`, `TrainDeparted` and `SetDown` on the event bus; the ending's
  train, waking up, the stamp and a new best as `GameRoot.Cue` (`UiCue`).
- **Found on the way:** the notice pulse and the alarm lines were wiped whenever the cast changed inside a layer
  (`NoticeReadout`, `RoleReadout`); they now survive a train.
- **Scripts that changed** (14 scripts, seeds 1–5 and 7; the other 74 of 84 runs are identical in time and outcome):
  - `chaotic-role.json`: 95.9 → 96.1 s (seed 5: 55.1 → 55.0 s). It used to wait for the train on the bare rails; it now waits
    on the platform for the man in the grey coat (the script itself was changed for that).
  - `speedrun.json`, seeds 2, 3, 4 and 7: 59.4 / 56.5 / 59.4 / 59.4 → 65.4 / 68.4 / 65.2 / 65.2 s until it is thrown out. One passenger no
    longer stands on the empty rails to land a hit. It still finishes no layer.
- **Old tests changed:**
  - `SuspicionSystemTests` (two), `DreamLayerTests`, `VerdictCarryTests`, `LayerDataTests`: people are counted or looked up with the
    train's riders included (`Everyone`).
  - `MissionSystemTests.TheBriefcase…`, `PlaytestFourTests.HandingOver…`: the train has to have rolled in before the hand-over.
  - `HintTests`: zone and tags in the log entries (the hint now looks at them); a walking key no longer closes the loss screen.
  - `SmokeTest`: "layer 2 is a bigger town" counts the riders.
- Screenshots and the ending as a video: `docs/screenshots/v1/` (720p and 1080p). The set-down is staged; the final screen is
  `careful-layers.json`, and once playtest 5's own run.
- **Verify:** `dotnet test` 657 passing; every script on seeds 1–5 and 7; playtest 5 replays exactly under its own data; Godot
  smoke (new: train, ending and its skip, both screens, the records file in every broken state) and 6 min soak green, worst 0
  managed bytes/frame.

**Next:** R5 (procedural audio) and R6 (release). R6 must know that exact state hashes differ between Windows and Linux.

## R5a — Title screen and options (2026-12-22)
Presentation only; the balance stays frozen.
- **Title** (`TitleScreen`, now the main scene): the painting over the whole window, cropped and never stretched, the logo in its
  dark wall, Start dreaming / Options / Quit on its counter, the best result in one line. A very slow drift, a flickering
  lamp. Tests and tools still start `Main.tscn` directly.
- **Pause** (`PauseMenu`): Esc or losing the window's focus. Continue, Options, Restart, Back to title. Esc on the final
  screen goes to the title.
- **Options** (`OptionsView`, the same in both places): volume, effects, ambience, mute, fullscreen, the list of keys. Kept in
  `user://settings.json` with the care of `records.json` (both through `SafeFile`).
- **Keyboard and mouse** in every menu: arrows or W/S, Enter or Space, Esc back.
- **"New best"** only when an older result was beaten; a first result says "First time".
- **Old tests changed:** `RunWordsTests` (a first result is `First`, not a new best), `SmokeTest` (the same on both screens).
- Screenshots: `docs/screenshots/r5/` (title with and without a best result, options, pause; 720p and 1080p, as JPEG).
- **Verify:** `dotnet test` 657 passing; all 14 scripts on seeds 1–5 and 7 print the same as before (84 of 84); Godot smoke,
  the new `MenuTest` (title, options, pause, focus, restart, final screen with real key and mouse events; a run with three pauses
  replays exactly; the settings file in every broken state) and 6 min soak green, worst 0 managed bytes/frame.

## R5b — Sound (2026-12-22)
31 effects and 6 loops, all generated in code (`godot/Scripts/Sound/`); no audio file in the repo. Presentation only.
- **Instruments** (`Synth`): struck wood, soft tones, filtered air, a small room. `SoundRecipes` has the effects, `BedRecipes` the
  loops, each with its loudness: these two files are where sound is tuned.
- **Beds:** the title's calm chord, the café's murmur, the empty night, the grey drone; a tension layer that grows with Dream
  Tension and gives way to a faster one while the dream is hostile. All fade over each other in 1.6 s and step back in the pause
  menu and in a blackout.
- **Never more than the picture** (`GameSounds`): what the player does or suffers is always heard; noticing, alarms, the duty bell
  and the train only while they are on the screen (and the screen is not black).
- **Board** (`SoundBoard`): 16 fixed voices, 3 of them for the alarm alone; one sound at most 3 times at once; small differences
  in pitch and level from its own chance. A limiter on the master bus keeps many loud things from clipping.
- **Built** while the title is already up: 0.3 s on this machine, 0.8 s on a single core; 8 MB.
- **`SoundCheck`** (new, in `godot-check.sh`) measures every sound as it will be played and fails on clipping, DC offset, silence, a
  jump at a loop point, a click at an end or more than 5 % above 4 kHz; and tries the board out (three at once, the alarm
  through a full board, the fades).
- **To listen:** the owner has all 37 sounds as WAV and `r5-sound-tour.mp4` (71 s: title, careful play, noticed and
  chased, a collapse, the train, the ending and the stamp). How to make them again: README, "Sound".

| Sound | Length (s) | Peak (dB) | Loudness (dB) | Main pitches (Hz) | Above 4 kHz |
| --- | --- | --- | --- | --- | --- |
| WalkWood | 0.22 | -11.2 | -27.0 | 118, 205, 102 | 0.0 % |
| WalkStone | 0.18 | -9.3 | -28.0 | 151, 420, 132 | 0.0 % |
| WalkGrass | 0.24 | -13.0 | -29.0 | 86, 670, 552 | 1.7 % |
| RunWood | 0.26 | -7.1 | -23.0 | 105, 140, 229 | 0.0 % |
| RunStone | 0.22 | -6.3 | -24.0 | 135, 390, 118 | 0.2 % |
| RunGrass | 0.28 | -10.3 | -25.0 | 78, 1513, 1289 | 2.2 % |
| Noticed | 0.90 | -8.8 | -18.0 | 310, 439, 1214 | 0.0 % |
| Alarm | 0.95 | -1.4 | -13.5 | 587, 493, 164 | 0.0 % |
| TurnsHostile | 2.60 | -1.4 | -17.7 | 62, 100, 73 | 0.0 % |
| Hit | 0.50 | -1.7 | -17.0 | 75, 86, 124 | 0.0 % |
| Collapse | 3.00 | -3.0 | -17.0 | 62, 124, 248 | 0.0 % |
| Hide | 0.60 | -6.3 | -22.0 | 132, 116, 156 | 0.1 % |
| ChangeClothes | 0.90 | -6.8 | -22.0 | 396, 651, 867 | 0.7 % |
| Refused | 0.50 | -5.8 | -20.0 | 137, 156, 118 | 0.0 % |
| DutyBell | 1.60 | -12.5 | -20.0 | 659, 1319 | 0.0 % |
| ItemTaken | 0.60 | -8.5 | -20.0 | 439, 293, 1211 | 0.0 % |
| Bend | 1.30 | -5.4 | -18.0 | 124, 140, 310 | 0.0 % |
| StepDone | 1.30 | -9.6 | -19.0 | 393, 331, 196 | 0.0 % |
| GameStart | 1.20 | -11.2 | -22.0 | 221, 331, 495 | 0.0 % |
| GameWin | 1.60 | -8.8 | -19.0 | 293, 587, 439 | 0.0 % |
| GameFail | 1.00 | -9.6 | -20.0 | 234, 293, 118 | 0.0 % |
| TrainArriving | 2.90 | -3.1 | -20.0 | 62, 102, 51 | 0.0 % |
| TrainDoors | 0.80 | -6.9 | -22.0 | 110, 151, 124 | 0.0 % |
| TrainLeaving | 2.90 | -5.4 | -20.0 | 78, 153, 100 | 0.0 % |
| SetDown | 0.70 | -5.5 | -20.0 | 129, 113, 296 | 0.0 % |
| LayerChange | 3.40 | -6.0 | -18.0 | 248, 97, 218 | 0.0 % |
| Stamp | 0.60 | -1.4 | -17.6 | 75, 175, 92 | 0.0 % |
| NewBest | 2.00 | -8.8 | -18.0 | 587, 371, 293 | 0.0 % |
| WakingUp | 4.50 | -7.5 | -18.0 | 175, 261, 331 | 0.0 % |
| MenuMove | 0.12 | -11.5 | -27.0 | 293 | 0.0 % |
| MenuSelect | 0.45 | -12.6 | -23.0 | 393, 261, 1085 | 0.0 % |
| Title (loop) | 12.00 | -10.8 | -25.0 | 86, 132, 221 | 0.0 % |
| Cafe (loop) | 12.00 | -12.4 | -27.0 | 97, 148, 250 | 0.0 % |
| Night (loop) | 12.00 | -15.1 | -28.0 | 110, 415, 622 | 0.0 % |
| Drone (loop) | 12.00 | -8.9 | -26.0 | 54, 83, 110 | 0.0 % |
| Tension (loop) | 12.00 | -6.3 | -23.0 | 73, 156, 54 | 0.0 % |
| Hostile (loop) | 12.00 | -4.5 | -22.0 | 73, 156, 59 | 0.0 % |

(Loudness: the loudest tenth of a second, with what lies below 200 Hz counting less.)
- **Nobody has listened yet.** The sounds were built from measurements and spectrograms; whether they are *nice* is the owner's call.
- **Verify:** `dotnet test` 657 passing; all 14 scripts on seeds 1–5 and 7 print the same as before (84 of 84); Godot smoke (new: what
  happened was heard, nobody off the screen was), menu, sound check and 6 min soak green, worst 0 managed bytes/frame with a
  sound started in every measured frame. On a real window: losing the focus pauses, closing it saves the recording.


## M1 — Music (2026-12-22)
Four songs made by the owner with ElevenMusic (`docs/credits.md`); presentation only, nothing in `src/`, `scripts/` or `tools/` changed.
- **Where:** title and layer 1 share a song that goes on when the dream starts, layers 2 and 3 have their own, fading over 2 s.
  It fades out for the ending; when the waking-up sound has rung out, the first song returns on the final screen.
- **Chase** (`MusicPlayer`): starts from its beginning on the next beat (5–9 ms off, measured on a real driver) while the calm song
  goes in 0.7 s; back in 2.5 s, the calm song where it was. Hostile again within 6 s: the same chase comes back.
- **Mix:** the alarm ducks the music by 8 dB for 0.7 s; pause and blackout hush it by 8 dB. While music plays the coded beds step
  back 8 dB, the hostile one 20 dB; with music off they are as loud as in R5b.
- **Options:** a Music volume, MUSIC ON/OFF and ALL SOUND ON/OFF, and the line "Music made with ElevenMusic"
  (`docs/screenshots/r5/*-options-*.jpg`). Old settings load with music on.
- **`SoundCheck`** now plays each file over its end as Godot does and compares, measures the level against the steps, the chime and
  the alarm, and tries out the fades, the chase, the duck and both switches. It takes about 25 s.

| Music | Length (s) | Goes on at (s) | Jump (x steepest step near it) | Usual loudness in the game (dB) | Loud moments (dB) |
| --- | --- | --- | --- | --- | --- |
| Cafe | 120.000 | 5.714292 | 0.18 | -32.8 | -29.3 |
| Night | 114.286 | 5.714292 | 0.27 | -32.7 | -29.2 |
| Deep | 120.000 | 5.714292 | 0.18 | -33.2 | -29.6 |
| Chase | 71.429 | 14.285708 | 0.51 | -30.1 | -26.2 |

(Same measure as the table above; loud moments: one tenth of the song is louder. The quietest walking step is at -29.0, the quietest running step at -25.0.)
- **To listen:** `m1-music-tour.mp4` (83 s; the last 8 s with the music off). Its soundtrack was matched against the
  four files: each song is where it should be, the café's goes on after the chase where it stopped, and none is in the last 8 s.
- **Verify:** `dotnet test` 657 passing; Godot smoke, menu, sound check and 6 min soak green, worst 0 managed bytes/frame.
- **Not judged yet:** whether the mix is *nice*. If the music is too quiet or too loud, the two numbers are in `Song.cs`.

### M1.1 — The songs begin at once (2026-12-22)
The owner: the volume is right, but the music "takes a long time to kick in".
- Every song begins where its drums and melody come in (`Song.Start`; 6–7 dB louder than the opening), at full strength.
- Title: music 16 ms after the menu. New layer and final screen: the new song at once, the old one goes in 2 s. After a chase the
  calm song is back in 1.4 s, where it was.
- **Old tests changed:** `SoundCheck` (a song no longer fades in, 1.5 s instead of 2.5 s after a chase); new there: each start is on a
  beat and clearly louder than what comes before it.
- A 46 s video (`--set start-movie`): its soundtrack was matched against the files, every song begins and goes on where it should.

## R6 — First alpha, 0.1.0 (2026-12-22)
Core and balance are frozen: nothing in `src/` changed. Nothing is public yet.
- **`scripts/build-release.ps1`** makes `build/WhatDidIDo-0.1.0-alpha-windows.zip` (about 79 MB, 200 MB unzipped): the exe with icon,
  name and version, its own .NET, `README.txt`, `LICENSES`. No tests, docs, debug files or paths of this machine in it (searched).
- **Version** small in the bottom right corner of the title (`application/config/version`).
- **Recordings:** a released game keeps the newest 20 automatic ones; F9 marks one as kept (`RecordingsFolder`, tested in `MenuTest`).
- **Tested, the zip itself:** unzipped to a path with a space and Greek letters, with an empty user folder in another such path and without
  dotnet on `PATH`; it ran on the .NET it brings. Title, play, F9, pause, options, music off, all sound off, fullscreen, back to
  title, quit; then a second start (fullscreen and the best result came back, 25 old recordings became 20, the window closed in the
  middle of a run). The sound was measured at the process: music, effects alone, silence. Exit code 0, no error in the log.
- **Tested, the same kind of build with the tests put in:** `SmokeTest` and `MenuTest` pass (layers, ending, final screen, records file).
- **Not tested:** another PC, Windows 10, another graphics card, a whole run by hand in the zip, what SmartScreen really shows.
- **For visitors:** README with GIF and pictures; `docs/release/` has the release notes and the texts for itch.io, open points marked
  "to confirm". `docs/screenshots/` thinned out from 32 to 6 MB (1080p twins gone).
- **Trailer:** 11 clips, 84 s, 1080p60, effects without music (`WorldShots --set trailer-movie --clip <name>`), played by the scripts.
- **Old tests changed:** none; `MenuTest` got two checks (version, recordings).
- **Verify:** `dotnet test` 657 passing; all 14 scripts on seed 7; Godot smoke, menu, sound check and 6 min soak green, worst 0 managed
  bytes/frame.

**Next:** the owner tests the zip and publishes; then what players report.

## Top 5 ideas for the next iteration
1. **Post-game verdict** on top of `LevelSummary.Replay` + `Judge.EvaluateLog` (e.g. "The dream found you… peculiar"), and
   merge `Wdid.Judgment` with STOP PLAYING GOD!'s module into one shared package (see decisions).
2. **Mission-required anomalies:** a step that *needs* Bend (e.g. bend the ticket barrier open) so the player must choose
   *when* and *where nobody watches* — the norm weights per step already support it.
3. **Readable NPC intent:** speech bubbles/emotes, a "being watched" indicator, last-known-position markers for searchers,
   and sound cues for loud anomalies, so players learn the rules by feel instead of by toast.
4. **Crowd behaviour:** real flows (commuter waves when the train arrives), NPC-NPC avoidance, and blending into a moving
   crowd as a mobile hiding spot; a habituation term so a repeated strange act becomes less surprising to the same NPC.
5. **Content pipeline:** more levels/missions from JSON (a tiny map editor or Tiled import), save/load UI on top of the
   already round-tripping `WorldState`, and controller support through the existing command layer.

## Opening the project on Windows (checklist)
- Install the **.NET 8 SDK** and the **Godot 4.7.2 .NET** editor (the standard build cannot run C#).
- Open `godot/project.godot`; let the first import finish, then **Build** (hammer icon) once before pressing Play.
- The editor may rewrite `project.godot` formatting and add `.import`/`.uid` files; that is expected (commit new `.uid` files).
- Keyboard uses physical key positions (WASD works on any layout). No network.
- Known limitations: bodies are interpolated between ticks while cones are drawn from the tick position (the
  exact data perception used), so a fast-moving NPC's cone can trail its body by up to one tick (~0.2 tiles); the
  screen-space distortion shader was verified with software OpenGL only.

Known issues: none blocking. Godot prints an ALSA warning when no sound device exists (harmless, headless runs use the dummy driver).

## R6.1 — Linux build (2026-12-22)
- `WhatDidIDo-0.1.0-alpha-linux.zip`, made by `scripts/build-release-linux.sh` with the unchanged 0.1.0 game code. Needs glibc 2.28 or newer.
- **Checked** on Ubuntu 24.04 with software OpenGL, no sound device and no dotnet on `PATH`, unzipped to a path with a space and Greek
  letters: title, start, walk, F9, pause, second start, quit. The owner then tried the zip too.
  **Not checked:** other distributions.
- **Tests on Linux:** 650 of 657 pass; the other 7 compare state hashes recorded on Windows (see `docs/decisions.md`). Menu test and sound check
  pass. The smoke test passes with `--fixed-fps 60`; without it one of its 48 time-lapse frames catches the status panel over a marked hiding
  place. The soak test passes with 14 simulated minutes; with 6 it never had an alarm on the screen.
