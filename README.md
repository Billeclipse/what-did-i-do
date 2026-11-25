# What Did I Do?

A dream-like town where the townspeople (**Projections**) turn hostile when you behave strangely for your current mission.
Hide, calm yourself down with short mini-games, and finish the mission. See `docs/plan.md` for the full design.

## Status
Prototype milestones M1–M7, S1 (suspicion tuned on recorded real play), S2 (noticing you can read on screen), S3a (three dream layers) and S3b (the dream's verdict, carried down) are done (see `docs/progress.md`); design
decisions are in `docs/decisions.md`.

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
`run-through-cafe.json` (context demo), `idle.json`, `careful-layers.json` (the careful player all the way down: three
layers, descending in between). The Godot smoke scenario lives in `godot/Tests/smoke_script.json`
and is also replayed by `dotnet test`.

A step can carry `"unless": "<wait condition>"` (e.g. `"missionComplete"`): it is skipped when that already holds — how
`careful-layers.json` retries the hand-over after a chase shoved the player off the spot. Skipped steps are reported as
one line per run, e.g. `already missionComplete: skipped 4 steps`, so the output shows which retries a run needed.

**Scripted runs never pass silently:** a wait that times out fails the run (SimRunner exits with 1, the tests and the Godot
smoke/soak tests fail), and so does hitting the script's `maxSeconds` before the last step. Mark a wait `"optional": true`
only when it may legitimately not happen on some seeds; it is then logged as `skipped` instead.
Options: `--seed N`, `--script file.json`, `--layer N` (start the script in that layer of the dream), `--carry tier` (as if the layer above ended with that verdict), `--replay recording.json`,
`--replay-loose recording.json`, `--timeline` (per-NPC suspicion account; of the last layer stayed in), `--every seconds`
(timeline interval), `--data folder` (load JSON overrides), `--quiet`.

## Dream layers
The Café Dream is three layers deep (`src/Wdid.Core/Data/layers.json`). A layer is the same level and mission under
modifiers on `balance.json`: norm weights, suspicion gain and decay, shock and alarm radius, vision range and angle,
tension, extra watchers placed from data, and how strange the picture looks. Layer 1 is the base balance exactly.
- Finish the mission, read the summary, press **Enter**: one layer deeper — new seed, fresh town, the mission from its
  first step. Finishing layer 3 wins the dream.
- The first collapse in a layer rewinds the step as always; the second one in the same stay throws you up one layer,
  where the mission starts again (`collapsesToKick` per layer; the first layer never throws anyone out).
- One run is one state, one action log and one recording however deep it goes; the descent is a recorded command.
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/careful-layers.json --quiet --every 30
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/human.json --layer 2 --quiet
```
SimRunner ends with one line per stay in a layer (time, first hostile, episodes, collapses, anomalies) and its verdict. A
script that is thrown out of a layer stops there (`THROWN OUT`); that is an outcome, not a failed wait.

## The verdict
After every layer the dream judges that stay from its part of the action log (`src/Wdid.Core/Data/verdicts.json`: rules
that score noticed acts, hostile episodes and collapses, and four tiers from "The dream barely noticed you" to "The dream
found you disturbing"). The verdict travels down (`verdictCarry` in `layers.json`): a clean one keeps a watcher away and
slows suspicion in the next layer, a bad one makes everyone start on edge, speeds suspicion up and adds a reserve watcher.
Being thrown out carries nothing. After layer 3 the final screen lists every layer's verdict and the verdict on the whole
descent. To see what a history does to a layer:
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json --layer 3 --carry unnoticed --quiet
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json --layer 3 --carry curious --quiet
```

## Recording real play
Every run in the game is recorded — seed, data version and every command with its tick — and saved to
`user://recordings/run-<date>_<time>.json` when the mission ends, on restart or quit, and whenever you press **F9**.
On Windows `user://` is under `%APPDATA%\Godot\app_userdata\` (the game prints the exact path in its output every time it
saves). Replay one exactly, with the suspicion account:
```bash
dotnet run --project tools/Wdid.SimRunner -- --replay "path/to/run-2026-11-07_14-03-22.json" --timeline
```
The replay must end in the recorded state (same tick, state hash and counters) or SimRunner exits with 1. It needs the
data the run was recorded with: the built-in data, `--data folder`, or a `data` folder next to the recording (each
`playtests/<date>/` keeps that snapshot); with none of them matching, the recording is refused (exit 2). `--timeline`
also works with `--script`, e.g. to compare with `scripts/human.json`.

Balance moves on after a playtest, so the real runs are also replayed *loosely* — the same inputs under today's data
(or `--data folder`), without the end-state check:
```bash
dotnet run --project tools/Wdid.SimRunner -- --replay-loose playtests/2026-11-14/normal.json --quiet
dotnet run --project tools/Wdid.SimRunner -- --replay-loose playtests/2026-11-14/normal.json --data path/to/tuned-data --timeline
```
It reports hostile episodes, collapses and peak suspicion up to the tick where the run *diverges* — where the player's
position, hiding, step or inventory first differs from the run replayed under the recorded data (the snapshot) — and for
the whole run (flagged unreliable after that tick), ending with one `LOOSE …` summary line. The four runs of
`playtests/2026-11-14` are balance tests this way (`PlaytestBalanceTests`): normal play turns the dream hostile about once,
rude play several NPCs, careful play nobody. Runs recorded before a rule change in *code* (here: the fare-dodge fix) no
longer replay exactly; the report says so and measures against today's code with the recorded data.

## Play
Open `godot/project.godot` in the Godot 4.7.2 **.NET** editor and press Play.

Controls: **WASD** move · **Shift** run · **Space** jump · **E** interact/take · **Q** bend · **H** hide / leave hiding spot.
Mini-games (while hidden): **Space** (Breathe: hold & release in the ring; Kick: press in the zone), **1–4** or arrows (Totem).
After the mission: **Enter** to go one layer deeper, **R** to start over. **F9** saves the run's recording at any time.

How it plays: what counts as "strange" depends on the mission step and the zone (running is strange in the café, normal when
catching the train). Projections only react to what they see (vision cones) or hear (loud acts through walls). Small oddities
add up in whoever keeps seeing them; one blatant act seen clearly (a theft, the staff-only kitchen, dodging the fare) shocks
its witness straight to suspicious, and the witness alerts the people around it. They go
green → yellow (uneasy) → orange (suspicious, follow you) → red (hostile, push you) → purple (searching). Break line of sight,
hide (H) and win calm-down mini-games to make the town friendly again. Failing a mini-game costs only time.

Reading the room without the toasts: a ring around you means someone sees you (pale blue while they are all friendly,
otherwise the colour of the worst watcher; thicker with more eyes). The screen edge glows only once a watcher is uneasy or
worse, and for a second after something you did was noticed. Friendly Projections that don't see you have faint vision
cones, so the cones that matter stand out. Every Projection with any suspicion carries it as an arc above its head — the
white notch is where it turns hostile — with **?** when suspicious and **!** when hostile. When a strange act is noticed, a ring bursts from you and from each witness: yellow = one saw it, orange = two or
three, red = a crowd; a white ring means a witness was shocked, and white lines run to everyone it alarms. Pursuers that lost
you show a crossed ring where they last knew you were.

Visual check without the editor (needs a display, e.g. Xvfb):
```bash
xvfb-run -a godot --path godot --rendering-driver opengl3 res://Tests/Screenshots.tscn -- --out /tmp/wdid-shots
```
On Windows run the Godot console executable the same way (no Xvfb); `--layer 3` starts in that layer, to see its look. Add `--script scripts/human.json --speed 2` for the
`s2_*` shots (watched, noticed by 1 / 2–3 / 4+, shock, alarm, suspicious, hostile, searching): the notice pulse lasts 0.6 s, so it needs a
watchable speed.
