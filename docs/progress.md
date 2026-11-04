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

## M7 – Balance & polish
Tuned with SimRunner sweeps (seeds 1–5 and 7) against the plan's targets; the targets are now tests
(`ScriptedRunTests.Balance_*`), so future tuning that breaks them fails `dotnet test`.

| Scenario | First hostile | Hostile episodes | Collapses | Mission |
| --- | --- | --- | --- | --- |
| `chaotic.json` (careless: runs in the café, stands on a table, steals cake, raids the kitchen, bends a lamp, jumps the barrier) | **14.7 s** | 1 | 0 | complete in ~75 s (after hiding twice, 3 wins / 1 failed game) |
| `sneaky.json` (careful: walks, waits for the chef to leave, runs only for the train) | never | **0** | 0 | complete in 38.5 s |
| `godot/Tests/smoke_script.json` (careful but spotted in the kitchen, hides, calms) | never | **0** | 0 | complete in ~30–34 s |
| `run-through-cafe.json` (context demo) | never | 0 | 0 | — (4 NPCs Uneasy, calm again within ~20 s) |

Main changes (see `docs/decisions.md` for the reasoning): suspicion gain 0.6 → 0.45; continuous samples cheaper
(run 0.5 → 0.25, standing on furniture 0.45 → 0.3, lingering 0.3 → 0.25); being in the staff-only kitchen stronger
(enter 0.6 → 0.8, lurking 0.3 → 0.4); slower escalation (min. 1 s per state); weaker gossip (rate 0.15 → 0.08,
boost 2.5 → 2.0, new `gossipCeiling` 0.8 so second-hand suspicion fades with each hop); gentler attacks
(pressure 9 → 6, cooldown 1.2 → 1.6 s, hostile bonus 6 → 4, pressure decay 0.8 → 1.0/s).
Also fixed: `moveTo` issued in the same tick as leaving a hiding spot was dropped; staring at the mission contact
counted as lingering; the summary's top list repeated the same reason.

### Sample output — `dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json --quiet --every 5`
```
== sneaky (seed 7) — A careful player: walks, orders, waits for the chef to leave the kitchen, slips out, runs only for the train.
  time   tick  step             anom  seen  tension  Fr Un Su Ho Se Ca  hidden
   5.0s    100  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  10.0s    200  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  15.0s    300  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  20.0s    400  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  25.0s    500  find_briefcase      3     0      0.0  22  0  0  0  0  0  no
  30.0s    600  leave_quietly       5     0      0.0  22  0  0  0  0  0  no
  35.0s    700  catch_train         0     0      0.0  22  0  0  0  0  0  no
  38.5s    769  (complete)          0     0      0.0  22  0  0  0  0  0  no
  script: [0.0s] walk into the cafe and order
  script: [3.6s] wait at the counter until the chef comes out to chat
  script: [30.5s] now running is normal: run for the train
== end: t=38.5s, mission COMPLETE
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
  20.0s    400  find_briefcase     10    23     39.8  18  0  3  1  0  0  no
      23.7s player hides (bush_east)
      24.6s mini-game failed (breathe)
  25.0s    500  find_briefcase      9     1     34.5  17  1  3  0  1  0  yes
      29.4s mini-game won (totem)
  30.0s    600  find_briefcase      0     0     19.8  17  2  0  0  1  2  yes
  35.0s    700  find_briefcase      0     0     17.6  21  0  0  0  1  0  yes
      35.6s mini-game won (breathe)
      35.7s the dream calms down
      37.3s mini-game won (kick)
      38.7s player leaves hiding (bush_east)
  40.0s    800  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  45.0s    900  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  50.0s   1000  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
  55.0s   1100  find_briefcase      0     0      0.0  22  0  0  0  0  0  no
      57.7s mission step completed: find_briefcase
      57.7s mission step: Leave without drawing attention.
  60.0s   1200  leave_quietly      10     6      6.6  22  0  0  0  0  0  no
      60.3s mission step completed: leave_quietly
      60.3s a train arrived
      60.3s mission step: Catch the train before it departs!
      64.1s player hides (phone_booth)
  65.0s   1300  catch_train         3     7      7.0  21  1  0  0  0  0  yes
      69.8s player leaves hiding (phone_booth)
  70.0s   1400  catch_train         0     0      2.9  22  0  0  0  0  0  no
      74.8s mission step completed: catch_train
      74.8s mission step: Hand the briefcase to the man in the grey coat.
  75.0s   1500  hand_over           1     0      0.0  22  0  0  0  0  0  no
      75.2s mission step completed: hand_over
      75.2s MISSION COMPLETE
  75.3s   1505  (complete)          1     1      0.9  22  0  0  0  0  0  no
  script: [0.0s] run into the cafe and around it
  script: [7.5s] jump onto a table and stand on it
  script: [13.7s] steal the cake
  script: [14.7s] the cafe turns on you: flee to the far bush in the park and hide
  script: [23.8s] fumble the first calm-down game, then win until the town is friendly
  script: [38.7s] walk back and raid the kitchen while the chef watches
  script: [61.2s] bend a lamp post in front of everyone, then flee into the phone booth
  script: [69.8s] jump the ticket barrier and catch the train
== end: t=75.3s, mission COMPLETE
   first hostile: 14.7s, hostile episodes: 1, collapses: 0, trains missed: 0
   anomalies: 53 (36 noticed), strangest: Bent the lamp (×1.0)
   hidden: 20.7s in 2 spot(s), mini-games won/failed: 3/1
   replay judgement: 53 findings, strongest: Bent the lamp (×1.0)
```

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
- Keyboard uses physical key positions (WASD works on any layout). No audio, no network.
- Known limitations: no audio; Projections do not collide with each other or the player; vision cones on screen are a
  visual approximation of Core's line of sight; the screen-space distortion shader was verified with software OpenGL only.

Known issues: none blocking. Godot prints an ALSA warning when no sound device exists (harmless, headless runs use the dummy driver).
