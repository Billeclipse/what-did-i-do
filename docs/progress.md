# Progress

| Milestone | Status |
| --- | --- |
| M1 – Scaffold | ✅ done |
| M2 – World & judgment foundation | ✅ done |
| M3 – Norms, perception & suspicion | ⏳ next |
| M4 – NPC hostility & hiding | — |
| M5 – Calm-down mini-games | — |
| M6 – Godot presentation | — |
| M7 – Balance & polish | — |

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

Next: norms wired into the pipeline, perception, suspicion/decay/gossip, Dream Tension.
