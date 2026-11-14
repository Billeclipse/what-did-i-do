# What Did I Do?

A dream-like town where the townspeople (**Projections**) turn hostile when you behave strangely for your current mission.
Hide, calm yourself down with short mini-games, and finish the mission. See `docs/plan.md` for the full design.

## Status
Prototype milestones M1–M7 are done (see `docs/progress.md`); design decisions are in `docs/decisions.md`.

## Layout
- `src/Wdid.Core` – pure C# simulation (no Godot), default JSON data in `src/Wdid.Core/Data`.
- `src/Wdid.Judgment` – reusable action log + judgment rules.
- `tests/` – xUnit tests. `tools/Wdid.SimRunner` – headless scripted runs. `scripts/` – SimRunner scripts and the Godot check script.
- `godot/` – Godot 4.7.2 .NET project (presentation only).

## Build & test
```bash
dotnet build WhatDidIDo.sln
dotnet test WhatDidIDo.sln
./scripts/godot-check.sh        # headless Godot import + C# build + smoke test + 6-minute soak test (fails on ERROR/FATAL/leak)
./scripts/godot-check.sh 1      # same with a 1-minute soak
```

## Headless scripted runs
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/chaotic.json --every 2
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/run-through-cafe.json
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/fail-minigame.json
```
Scripts: `sneaky.json` (careful player), `human.json` (normal, not careful), `chaotic.json` (careless player who gets caught:
the dream collapses, then they finish from the checkpoint), `fail-minigame.json` (spotted, hides, fails one calm-down game,
wins one), `caught-then-careful.json` (careless until the dream collapses, careful afterwards — must not collapse again),
`run-through-cafe.json` (context demo), `idle.json`. The Godot smoke scenario lives in `godot/Tests/smoke_script.json`
and is also replayed by `dotnet test`.

**Scripted runs never pass silently:** a wait that times out fails the run (SimRunner exits with 1, the tests and the Godot
smoke/soak tests fail), and so does hitting the script's `maxSeconds` before the last step. Mark a wait `"optional": true`
only when it may legitimately not happen on some seeds; it is then logged as `skipped` instead.
Options: `--seed N`, `--script file.json`, `--replay recording.json`, `--timeline` (per-NPC suspicion account),
`--every seconds` (timeline interval), `--data folder` (load JSON overrides), `--quiet`.

## Recording real play
Every run in the game is recorded — seed, data version and every command with its tick — and saved to
`user://recordings/run-<date>_<time>.json` when the mission ends, on restart or quit, and whenever you press **F9**.
On Windows `user://` is under `%APPDATA%\Godot\app_userdata\` (the game prints the exact path in its output every time it
saves). Replay one exactly, with the suspicion account:
```bash
dotnet run --project tools/Wdid.SimRunner -- --replay "path/to/run-2026-11-07_14-03-22.json" --timeline
```
The replay must end in the recorded state (same tick, state hash and counters) or SimRunner exits with 1; a recording
made with different data files is refused (exit 2). `--timeline` also works with `--script`, e.g. to compare with
`scripts/human.json`.

To try a balance change on real play, replay the inputs under other data without the end-state check:
```bash
dotnet run --project tools/Wdid.SimRunner -- --replay-loose playtests/2026-11-14/normal.json --data path/to/tuned-data --quiet
```
It reports hostile episodes, collapses and peak suspicion up to the tick where the run *diverges* — where the player's
position, hiding, step or inventory first differs from the run replayed under the recorded data — and for the whole run
(flagged unreliable after that tick), ending with one `LOOSE …` summary line.

## Play
Open `godot/project.godot` in the Godot 4.7.2 **.NET** editor and press Play.

Controls: **WASD** move · **Shift** run · **Space** jump · **E** interact/take · **Q** bend · **H** hide / leave hiding spot.
Mini-games (while hidden): **Space** (Breathe: hold & release in the ring; Kick: press in the zone), **1–4** or arrows (Totem).
After the mission: **R** to play again. **F9** saves the run's recording at any time.

How it plays: what counts as "strange" depends on the mission step and the zone (running is strange in the café, normal when
catching the train). Projections only react to what they see (vision cones) or hear (loud acts through walls). They go
green → yellow (uneasy) → orange (suspicious, follow you) → red (hostile, push you) → purple (searching). Break line of sight,
hide (H) and win calm-down mini-games to make the town friendly again. Failing a mini-game costs only time.

Visual check without the editor (needs a display, e.g. Xvfb):
```bash
xvfb-run -a godot --path godot --rendering-driver opengl3 res://Tests/Screenshots.tscn -- --out /tmp/wdid-shots
```
