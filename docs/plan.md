# WHAT DID I DO? — Proof of Concept Plan

> This file is the single source of truth for the AI agent working on this repo.
> Read it fully before writing any code. Follow the milestones in order.

---

## 0. How you (the agent) should work

- You are working **autonomously in a cloud session**. Nobody will answer questions mid-run.
  When something is unclear, make the most reasonable decision, write it down in
  `docs/decisions.md` (date, decision, reason, alternatives), and keep going.
- Work milestone by milestone (section 7). After each milestone:
  1. `dotnet build` and `dotnet test` must pass.
  2. The headless Godot checks in section 6 must pass.
  3. Update `README.md` and `docs/progress.md` (what was done, what is next, known issues).
  4. Make **one commit per milestone** with a clear message (e.g. `M3: suspicion and NPC hostility`).
- Prefer small, readable classes over clever code. This is a **base to build on for years**, not a game jam.
- Never add paid assets or external services. Art is CC0 only (Kenney packs, `docs/design-art.md` A6): only the files used, under `godot/assets/<pack>/` with the pack's licence file and a row in `docs/credits.md`, < 10 MB in total; whatever no pack has is drawn in code (Godot shapes, `_Draw` calls, shaders). Two exceptions, approved by the owner (2026-12-22): the two AI-generated title pictures in `godot/assets/key-art/` and the four songs in `godot/assets/music/` (made with ElevenMusic). All other sound is generated in code. *(Until 2026-12-15: code-drawn visuals only, no binary art.)*
- No network calls at runtime. No telemetry.
- If a milestone is too big to finish, finish a smaller vertical slice of it cleanly rather than leaving half-broken code.
- Create `AGENTS.md` and `CLAUDE.md` at the repo root (identical content): a short summary of the rules in sections 0, 3 and 6 so future agents pick them up automatically.

---

## 1. The game in one paragraph

Inspired by the idea from *Inception* that a dreamer's subconscious attacks anyone who behaves strangely:
you play a character moving through a dream-like town while following a **mission**.
The townspeople (**Projections**) are friendly as long as you behave "normally" for the situation.
The moment you do something **out of the ordinary** for your current mission, they notice, grow
suspicious, and eventually **turn hostile and attack you**. To make the world friendly again you must
**hide** and **calm yourself down** by succeeding at short **mini-games**. Failing a mini-game is never
punished: it only costs you time.

### Design pillars
1. **Context is everything** – "normal" depends on what the mission currently expects. Running is strange in a quiet café but normal when the mission says "catch the train".
2. **The world reacts, it doesn't punish** – hostility is a consequence of behaviour, and it can always be undone by hiding and calming down.
3. **No fail states in mini-games** – failure costs time, never health, items or progress.

---

## 2. Tech stack (fixed — do not change)

| Item | Choice |
| --- | --- |
| Engine | Godot **4.7.2 stable, .NET build** (`godot` on PATH, run with `--headless` in the cloud) |
| Language | C# (.NET 8, `LangVersion` latest, `Nullable` enabled) |
| Tests | xUnit + FluentAssertions (or plain xUnit asserts if NuGet is unavailable) |
| Rendering | 2D, top-down, placeholder shapes (3D can come later because Core is engine-agnostic) |
| Data | JSON config files for all balance numbers, norms, missions and mini-games |

---

## 3. Architecture rules (most important section)

### 3.1 Repository layout
```
/WhatDidIDo.sln
/src/Wdid.Core/                # pure C# simulation – NO Godot references, ever
/src/Wdid.Core/Data/           # default JSON: balance, norms, missions, map (copied to output)
/src/Wdid.Judgment/            # reusable action log + judgment module (see 3.4)
/tests/Wdid.Core.Tests/        # xUnit tests for Core
/tests/Wdid.Judgment.Tests/    # xUnit tests for the judgment module
/tools/Wdid.SimRunner/         # console app: scripted runs headless, prints suspicion/hostility timelines
/godot/                        # Godot project (project.godot, scenes, C# presentation scripts)
/godot/Scripts/                # thin adapters: read Core state, draw it, send player input as commands
/docs/plan.md                  # this file
/docs/decisions.md             # architecture/design decisions log
/docs/progress.md              # milestone status
/.gitignore                    # .godot/, bin/, obj/, *.user, export builds
```
- `godot/*.csproj` references `Wdid.Core` and `Wdid.Judgment` via `ProjectReference`.
- Core projects target `net8.0`. The Godot project uses `Godot.NET.Sdk/4.7.2`.

### 3.2 Simulation rules
- **Core owns all game state and rules.** Godot only renders, plays feedback and forwards input.
- **Deterministic:** all randomness goes through one injectable `IRandom` seeded per run. Same seed + same commands = identical result. Write a test that proves it.
- **Fixed tick:** `World.Tick(dt)` with a fixed step (e.g. 1/20 s). Godot calls it from `_PhysicsProcess` with an accumulator.
- **The world is a tile grid in Core:** walls, doors, zones (café, street, station, staff-only…), hiding spots. Core does its own line-of-sight (grid raycast) and pathfinding (A*), so NPC behaviour is fully testable without Godot. Godot draws the grid and interpolates positions smoothly.
- **Commands in, events out:** player input becomes `ICommand` objects (`MoveCommand`, `RunCommand`, `InteractCommand`, `TakeItemCommand`, `JumpCommand`, `BendCommand`, `HideCommand`, `MiniGameInputCommand`…). The world publishes events (`ActionPerformed`, `AnomalyNoticed`, `NpcStateChanged`, `PlayerSpotted`, `PlayerHidden`, `MiniGameStarted/Succeeded/Failed`, `MissionStepCompleted`…) through an `IEventBus`.
- **Systems pattern (ECS-lite):** plain data (`Player`, `Npc`, `WorldMap`, `MissionState`) + small systems implementing `IWorldSystem { void Update(WorldContext ctx); }` in a defined order: Input → Movement → Perception → NormEvaluation → Suspicion → NpcBehaviour → Hiding → MiniGame → Mission.
- **Data-driven:** every tunable number, every norm and every mission lives in JSON loaded into typed `*Config` records. No magic numbers in systems.
- **Serializable state:** `WorldState` must round-trip through `System.Text.Json` (save/load comes later; prove it works with a test now).

### 3.3 Code style
- One public type per file, file-scoped namespaces, `sealed` by default, records for immutable data.
- XML doc comment on every public type explaining *why* it exists.
- No static mutable state. No singletons in Core.

### 3.4 Shared judgment module (reused across games)
A sister project, **STOP PLAYING GOD!**, has a judgment module (`Spg.Core.Judgment`) built on the same idea:
record what the player does, then judge it. In this repo, build the equivalent as its own project, `Wdid.Judgment`, with
**no dependency on game-specific types**:
- `ActionRecord` (tick, actor id, action type id, tags, position/zone id, free-form properties).
- `ActionLog` (append-only, queryable by time window, actor, tag).
- `IJudgmentRule` → evaluates an action (or a window of actions) against a context and returns a weighted `JudgmentResult` with a human-readable reason.
- `Judge` → runs a set of rules and aggregates results.

In this game the "judge" is the dream itself: norms are `IJudgmentRule`s, and their results feed suspicion.
Keep the API generic enough that the two games' modules could later be merged into one shared library.
Note in `docs/decisions.md` how that merge would work (e.g. a shared repo consumed as a NuGet package or git submodule).

---

## 4. Prototype scope (what to build)

### 4.1 One vertical-slice level: "The Café Dream"
A small town block: a café (with a staff-only kitchen), a street, a park with benches and bushes, and a train station.
~15–25 Projections with simple daily routines (sit, queue, walk a route, read a newspaper, wait for the train).
At least 5 hiding spots (bushes, a phone booth, a restroom, a crowd you can blend into while standing still, behind the station kiosk).

### 4.2 The mission (drives what "normal" means)
A mission is a list of steps in JSON. Each step defines its **expected context** (which norms apply and how strongly).
Prototype mission, "The Briefcase":
1. *Enter the café and order a coffee.* (calm context: walking, queueing, talking are normal)
2. *Find the briefcase hidden in the staff-only kitchen.* (entering staff-only is unusual; being seen there is very suspicious)
3. *Leave without drawing attention.* (carrying a briefcase is normal; running is strange)
4. *Catch the train before it departs.* (context changes: **running becomes normal**, but jumping over the ticket barrier is not)
5. *Hand the briefcase to the man in the grey coat.* (end of level → level summary, see 4.7)

### 4.3 Norms (what counts as "out of the ordinary")
Every player action is recorded in the `ActionLog` and evaluated against the norms active in the current mission step and zone.
Starter norms (all weights/thresholds in JSON):
| Norm | Anomaly when… |
| --- | --- |
| *Keep a normal pace* | running/sprinting where the context doesn't call for it |
| *Respect private spaces* | entering staff-only/restricted zones, especially while seen |
| *Don't take what isn't yours* | taking items without paying/permission |
| *Behave like everyone else* | jumping on furniture, climbing, walking against crowd flow, standing on tables |
| *Don't bend the dream* | using **Bend** (the player's dream ability: move/reshape an object). Huge anomaly, but some mission steps may require it later |
| *Don't linger oddly* | staying too long in one spot staring at someone, circling an NPC |

Each evaluation produces an **anomaly score** (0–1) with a reason, e.g. "Ran through a quiet café (×0.6)". Anomalies only matter if someone **perceives** them (4.4).

### 4.4 Perception & suspicion
- Each Projection has a vision cone (range, angle) and a hearing radius (loud actions are heard through walls).
- When an NPC perceives an anomaly, its personal **Suspicion** rises by anomaly × perception strength × NPC trait (`alertness` 0–1). Suspicion decays slowly when nothing strange happens.
- **Gossip:** suspicious NPCs spread a fraction of their suspicion to nearby NPCs who can see them.
- A global **Dream Tension** (0–100) = weighted average of NPC suspicion, plus a bonus when many NPCs are hostile. It drives music/visual distortion in Godot (colour shift, wobble).

### 4.5 NPC states
State machine per Projection (thresholds in JSON):
`Friendly → Uneasy → Suspicious → Hostile (attacks) → Searching → Calming → Friendly`
- **Uneasy:** stops routine, looks at the player.
- **Suspicious:** follows the player at a distance, calls others over (boosts gossip).
- **Hostile:** chases and attacks. Prototype attack = contact pushes the player back and raises Tension. No death in the prototype; if Tension hits 100 the dream "collapses" and the player respawns at the last mission step (the only real penalty in the game, and it comes from being caught, never from mini-games).
- **Searching:** lost sight of the player; goes to last known position, checks nearby hiding spots with a chance based on alertness.
- **Calming:** returns to routine as suspicion falls below the threshold.

### 4.6 Hiding & calming mini-games (core mechanic of this prototype)
- The player can **hide** in a hiding spot when no hostile NPC currently sees them.
- While hidden, the player starts a **calm-down mini-game**. Each success lowers Dream Tension and the suspicion of all NPCs by a configurable amount; after enough successes, hostile NPCs move to Searching → Calming → Friendly.
- **Failure is never punished:** a failed mini-game simply ends and the player may start another. The only cost is time passing, during which Searching NPCs keep looking (and may eventually check this hiding spot, forcing the player to move to another one). Write a test proving that failing a mini-game changes nothing except elapsed time and the mini-game counter.
- Mini-game logic lives in Core (pure, deterministic, testable); Godot only draws it and forwards input.
- Three mini-games for the prototype (randomly chosen, never the same twice in a row):
  1. **Breathe** – hold to inhale while a circle grows, release in the target window; 3 good breaths = success.
  2. **Totem** – a short sequence of 4–6 symbols flashes; repeat it (Simon-style).
  3. **Kick** – a marker sweeps across a bar; press when it's inside a shrinking target zone, 3 times in a row.
- Interface: `IMiniGame { Start(seed); Apply(MiniGameInput); Tick(dt); MiniGameStatus Status; }`, registered in a `MiniGameRegistry` so new mini-games can be added without touching other code.

### 4.7 End-of-level summary (hook for the "judged after the game" idea)
When the mission completes, show a short summary built from the `ActionLog` through `Wdid.Judgment`:
how many anomalies, the "strangest thing you did", how many times you turned the dream hostile, time spent hiding, mini-games won/failed.
Do **not** add win/lose judgment yet. Just make sure the data and the `Judge` API make it easy to add a post-game verdict later.

### 4.8 Godot presentation (minimal but pleasant)
- Top-down view of the level grid. Player = circle with a facing indicator, Projections = circles coloured by state (green friendly → yellow uneasy → orange suspicious → red hostile → purple searching), vision cones drawn faintly.
- HUD: current mission step text, Dream Tension meter, "hidden" indicator, small toast when an anomaly is noticed ("Someone saw you run").
- Dream distortion feedback that scales with Tension: screen tint, slight wobble shader or camera sway.
- Mini-game overlay screens for the three mini-games.
- Controls: WASD move, Shift run, Space jump, E interact/take, Q Bend, H hide/leave hiding spot.
- Keep presentation scripts thin: no game rules in Godot scripts.

### 4.9 Explicitly out of scope for now (but leave room for it)
- More levels/missions, a story, dialogue trees.
- Post-game win/lose verdict (see 4.7; the API is ready for it).
- 3D presentation, real art, audio, save/load UI, controller support, localisation.
Mention in `docs/decisions.md` where each would plug in.

---

## 5. Testing requirements
- Every system has unit tests for its rules (happy path + at least one edge case).
- Required tests:
  - Determinism: same seed + same command script → identical `WorldState` after 10,000 ticks.
  - **Context matters:** running in mission step 1 (café) produces an anomaly; running in step 4 (catch the train) does not.
  - Anomalies are only acted on when perceived: an anomaly behind a wall with no sound produces no suspicion.
  - Line of sight and vision cone geometry (grid raycast) edge cases.
  - Gossip spreads suspicion only to NPCs that can see the suspicious NPC.
  - NPC state transitions follow the thresholds in config, in order, with hysteresis (no flickering between two states).
  - Hiding: an NPC that loses sight goes to Searching; a hidden player not seen does not raise suspicion.
  - Mini-games: each of the three can be won with correct input and lost with wrong input; **failure changes nothing except time and the counter**.
  - Calming: enough mini-game successes return all NPCs to Friendly.
  - Judgment module: rules aggregate correctly; the log can be queried by window/actor/tag.
  - Serialization round-trip of `WorldState`.
- `tools/Wdid.SimRunner`: `dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/run-through-cafe.json` replays a scripted command list and prints a timeline (tick, anomalies, Tension, count of NPCs per state). Include at least two scripts: a "sneaky" run and a "chaotic" run. Paste sample output into `docs/progress.md`.

---

## 6. Build & verify commands (must work headless in the cloud)
```bash
dotnet build WhatDidIDo.sln
dotnet test WhatDidIDo.sln
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/chaotic.json

# Godot (headless): import assets, build C#, run the smoke test
godot --headless --path godot --import
dotnet build godot/WhatDidIDo.Godot.csproj
godot --headless --path godot res://Tests/SmokeTest.tscn --quit-after 900
```
- Create `godot/Tests/SmokeTest.tscn` + script: loads the level, feeds a scripted sequence (walk into the café, run, enter the kitchen, get spotted, hide, auto-complete a mini-game, wait for NPCs to calm, complete the mission), checks the expected events happened, prints `SMOKE TEST PASSED` and exits with code 0 (or prints the failure and exits with code 1).
- Treat any `ERROR:` / `SCRIPT ERROR:` line in Godot's headless output as a failure and fix it.
- If `godot` is not available in the environment, still complete everything else, and note it in `docs/progress.md`.

---

## 7. Milestones

**M1 – Scaffold**: solution, projects, references, `.gitignore`, `AGENTS.md`/`CLAUDE.md`, empty Godot project that opens headless, one passing test, README with build steps.

**M2 – World & judgment foundation**: tile map + JSON level loading, player movement/actions as commands, `Wdid.Judgment` (ActionLog, rules, Judge), NPC routines with A* pathing, deterministic RNG, events, SimRunner skeleton.

**M3 – Norms, perception & suspicion**: mission steps with context, the six norms, vision cones/hearing, suspicion + decay + gossip, Dream Tension.

**M4 – NPC hostility & hiding**: full NPC state machine, chase/attack/push-back, dream collapse + respawn, hiding spots, searching behaviour.

**M5 – Calm-down mini-games**: `IMiniGame`, registry, Breathe, Totem, Kick, calming effects, no-penalty-on-failure guarantee.

**M6 – Godot presentation**: level view, state colours, vision cones, HUD, distortion feedback, mini-game overlays, mission flow, end-of-level summary, SmokeTest scene.

**M7 – Balance & polish**: use SimRunner scripts to tune numbers so that a careless player turns the café hostile within ~1 minute and a careful player can finish the mission with 0–2 hostile episodes; update docs; list the top 5 ideas for the next iteration in `docs/progress.md`.

---

## 8. Definition of done (whole prototype)
- A player can open `godot/` in the Godot 4.7.2 .NET editor on Windows, press Play, follow "The Briefcase" mission, see Projections react to strange behaviour in context, get chased, hide, calm the dream down through mini-games (failing some without penalty), finish the mission and see the end-of-level summary.
- All tests pass, SmokeTest passes headless, docs are current.
