# Progress

| Milestone | Status |
| --- | --- |
| M1 – Scaffold | ✅ done |
| M2 – World & judgment foundation | ✅ done |
| M3 – Norms, perception & suspicion | ✅ done |
| M4 – NPC hostility & hiding | ✅ done |
| M5 – Calm-down mini-games | ✅ done |
| M6 – Godot presentation | ✅ done |
| M7 – Balance & polish | ⏳ next |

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
- `ScriptRunner` `autoMiniGames` mode (win/lose) uses the games' own auto-players; `chaotic.json` now flees, hides, fails one game and wins the rest.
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

Next: balance with SimRunner, polish, docs, ideas for the next iteration.
