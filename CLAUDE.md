# Agent rules for this repo (summary of docs/plan.md §0, §3, §6)

`docs/plan.md` is the single source of truth. Read it before changing anything.

## How to work
- Work autonomously; when unsure, decide, log it in `docs/decisions.md` (date, decision, reason, alternatives) and continue.
- One milestone at a time. After each: `dotnet build` + `dotnet test` green, headless Godot checks green,
  update `README.md` and `docs/progress.md`, then one commit per milestone.
- Small, readable classes. This is a long-lived base, not a jam.
- No paid assets, external services, runtime network calls or telemetry. Art: CC0 only, under `godot/assets/<pack>/`
  with each pack's licence file and a row in `docs/credits.md` (< 10 MB total); anything else is drawn in code. Audio is
  procedural (built in code). The only two exceptions, approved by the owner, both AI-generated, not CC0, not MIT: the two
  title pictures and the icon cut from the logo in `godot/assets/key-art/` and the four songs in `godot/assets/music/` ("Made with ElevenMusic"); add
  nothing else there.

## Architecture
- `src/Wdid.Core`: pure C# simulation, **never** references Godot. Owns all state and rules.
- `src/Wdid.Judgment`: generic action log + judgment rules; no game-specific types.
- `godot/`: thin presentation adapters only (draw Core state, forward input as `ICommand`s).
- Deterministic: all randomness through the injected `IRandom`; fixed tick `World.Tick()`; same seed + same commands = same state.
- World is a tile grid in Core (own line of sight + A*). Commands in, events out (`IEventBus`).
- Systems (`IWorldSystem`) run in a fixed order: Input → Movement → Perception → NormEvaluation → Suspicion →
  NpcBehaviour → Tension → Hiding → MiniGame → Mission.
- Dream layers (`layers.json`) are modifiers composed into the config a layer is played with (`LayerComposer`); systems never
  ask which layer it is. Layer changes happen in `World.Tick()` before the pipeline, never inside a system. Layer 1 must stay
  the base balance (the validator enforces it). Verdicts (`verdicts.json`) judge a stay's log window through
  `Wdid.Judgment` (`ActionMatchRule`, `VerdictScale`); their carry into the next layer is composed the same way.
- Every tunable number, norm and mission lives in JSON (`src/Wdid.Core/Data`) loaded into typed `*Config` records.
- `WorldState` must round-trip through System.Text.Json.
- Style: one public type per file, file-scoped namespaces, `sealed` by default, records for immutable data,
  XML doc comment on every public type explaining *why* it exists, no static mutable state, no singletons in Core.

## Verify (must pass headless)
```bash
dotnet build WhatDidIDo.sln
dotnet test WhatDidIDo.sln
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/chaotic.json
./scripts/godot-check.sh   # import, build Godot C#, SmokeTest + SoakTest; fails on any ERROR/FATAL/leak line
```
- Views must not allocate per frame (the soak test measures it); collision: bodies never overlap (tests enforce it).
