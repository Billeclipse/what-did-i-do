<p align="center"><img src="godot/assets/key-art/title-logo.png" alt="What Did I Do?" width="640"></p>

*You're in someone else's dream, on a small errand: order a coffee, find a briefcase, catch a train. The dream doesn't
care what you do. It cares whether what you do is **strange for who you are and what you're doing here**. Run through a
quiet café and the Projections start watching; take something in plain sight and one of them won't let it go. Push your
luck and the whole town turns on you.*

![Walking into the staff-only kitchen, being noticed, chased down the alley and hiding in a phone booth](docs/media/gameplay.gif)

A top-down stealth-of-manners game in Godot 4 / C#. Every glance, every alarm and every chase comes from a deterministic
simulation you can replay tick by tick. **First alpha: 0.1.0, for Windows and Linux.**

| | |
| --- | --- |
| ![Title screen](docs/media/title.jpg) | ![The café notices somebody in the staff-only kitchen](docs/media/noticed.jpg) |
| ![The dream has turned hostile: a chase down the alley](docs/media/chase.jpg) | ![Layer 3, dressed as a waiter in the wrong place](docs/media/layer-3.jpg) |

## Play
- **Download:** `WhatDidIDo-0.1.0-alpha-windows.zip` or `-linux.zip` from [Releases](https://github.com/Billeclipse/what-did-i-do/releases).
  Unzip the whole folder and open `WhatDidIDo.exe`: nothing to install, no .NET or Godot needed, no network. The exe is
  not signed, so Windows may warn about an unknown publisher ("More info", then "Run anyway").
  On Linux open `WhatDidIDo.x86_64`; if it does not start: `chmod +x WhatDidIDo.x86_64`.
- **From source:** see [Build from source](#build-from-source); then open `godot/project.godot` in Godot and press Play.
- **Feedback:** [open an issue](https://github.com/Billeclipse/what-did-i-do/issues). A recording of the run helps most (F9 keeps one;
  where they are: [Recording real play](#recording-real-play)).

### Controls
| Key | Action |
| --- | --- |
| **W A S D** | move (physical key positions, so it works on any keyboard layout) |
| **Shift** | run (about 4 s of breath, back after about 6 s; out of breath you can neither run nor jump) |
| **Space** | jump |
| **E** | interact / take; while hidden at a uniform spot: put a uniform on or take it off; in a role: serve the guest who asked |
| **Q** | bend (things that shouldn't bend) |
| **H** | hide / leave a hiding spot |
| **Space**, **1–4** / arrows | calm-down mini-games while hidden (Breathe, Kick / Totem) |
| **Enter** | after a layer: go one layer deeper |
| **N** | after a layer: show or hide the numbers |
| **R** | after a layer: start over |
| **F9** | keep a recording of the run |
| **Esc** | pause (also when the window loses focus): continue, options, restart, back to title |
| **Tab** (hold) | show the whole map |

### How it plays
What counts as "strange" depends on the mission step and the zone: running is strange in the café, normal when catching the
train. Projections only react to what they see (vision cones) or hear (loud acts through walls). Small oddities add up in
whoever keeps seeing them; one blatant act seen clearly (a theft, the staff-only kitchen, dodging the fare) shocks its
witness straight to suspicious, and the witness alerts the people around it. They go
green → yellow (uneasy) → orange (suspicious, follow you) → red (hostile, push you) → purple (searching). Break line of
sight, hide (**H**) and win calm-down mini-games to make the town friendly again. Failing a mini-game costs only time.
While the dream is hostile no mission step can be finished. Get caught and the dream collapses: the screen goes black and
everyone is back where the step began. A second collapse in the same layer throws you out, one layer up; in layer 1 the
layer starts over. The game explains little up front: every layer has something of its own to find out, and after a loss
the dream says what turned it and gives one hint. While you are hunted, hiding places close by light up; pressing H too far
from one lights up the nearest for a moment. A small arrow at the screen edge points to the current goal when it is off screen. Finish the third layer and you wake up; the final screen has a title for how you played, and your
best results are kept. Pursuers get faster with every layer: always faster than you walk, never faster than you run.

Reading the room without the toasts: a ring around you means someone sees you (pale blue while they are all friendly,
otherwise the colour of the worst watcher; thicker with more eyes). The screen edge glows only once a watcher is uneasy or
worse, and for a second after something you did was noticed. Friendly Projections that don't see you have faint vision
cones, so the cones that matter stand out. Every Projection with any suspicion carries it as an arc above its head — the
white notch is where it turns hostile — with **?** when suspicious and **!** when hostile. When a strange act is noticed, a
ring bursts from you and from each witness: yellow = one saw it, orange = two or three, red = a crowd; a white ring means a
witness was shocked, and white lines run to everyone it alarms. Pursuers that lost you show a crossed ring where they last
knew you were.

Roles on screen: a small uniform marks where one lies (an apron for the waiter, a cap for the conductor). Hidden there,
**E** changes: a ring fills over 1.5 s at the spot. In a role you wear it on the map, and a badge on the right edge of the
screen names it (it moves out of the way of anyone who would be under it); the real staff wear the same uniform. Someone who wants serving gets a bell above their head inside a ring that
empties as the time runs out — it rings when they ask and keeps ringing, turns red when it's nearly too late and green
while you serve (**E** next to them); a green tick or a red cross shows how it ended. Anyone who saw you change carries an
eye: they know, and the role does nothing in front of them.

## Build from source
Requirements: the **.NET 8 SDK** and the **Godot 4.7.2 .NET** editor (the standard Godot build cannot run C#). No other
downloads: the few sprite sheets and pictures are in the repo, no services, no network at runtime.
```bash
git clone https://github.com/Billeclipse/what-did-i-do.git
cd what-did-i-do
dotnet build WhatDidIDo.sln      # simulation + tools
dotnet test WhatDidIDo.sln       # the whole rule set is under test
```
Then open `godot/project.godot` in the Godot .NET editor, let the first import finish, press **Build** (hammer icon) once
(until then Godot reports that the autoload `App` is missing), then **Play**. To watch the simulation without Godot, run a scripted player headless:
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json
```

### Build the release
`scripts/build-release.ps1` (Windows; also needs Godot's export templates) makes the zip that players get, with its own .NET,
a README and all licences, in `build/`, and prints its size and SHA-256:
```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1
```
`scripts/build-release-linux.sh` does the same for Linux, on Linux (also needs `zip`).

## Status
An alpha: one level (the Café Dream) in three dream layers, each with a rule of its own, two disguises, a verdict on how you
played, best results, sound and music. Keyboard only, in English, for Windows and Linux. There is no web version: Godot 4.7 cannot
export C# projects to the web. Next: what players of the alpha report. What was built when: `docs/progress.md`; the
design: `docs/plan.md`, `docs/GDD-roles.md` and `docs/design-art.md`; decisions and their reasons: `docs/decisions.md`.

## Made with AI tools
Honestly: the title painting, the logo and the icon were generated with AI tools in Picsart, the music with ElevenMusic,
and the code, with the sound effects it generates, was written with an AI coding assistant (Claude Code), directed and playtested by the
project owner. The sprites, the UI frames and the pixel font are not: they are Kenney's CC0 packs.

## License
Code under the [MIT License](LICENSE). Art: CC0 by Kenney (see [`docs/credits.md`](docs/credits.md)): the world and the
people, the "?"/"!" balloons, the UI frames and the KenPixel titles;
the other signals and the uniforms are still drawn in code. The title painting, logo and icon (`godot/assets/key-art/`) are
AI-generated key art by the project owner: **not** CC0 and **not** under the MIT License. Every sound effect is
generated in code. **Music made with [ElevenMusic](https://elevenmusic.io)** (`godot/assets/music/`): AI-generated, also **not** CC0 and
**not** under the MIT License.

---

# For developers
Everything below is for working on the game: architecture, the headless tools, and how balance is tested against real
play. Agent and contributor rules are in `CLAUDE.md`.

## Layout
- `src/Wdid.Core` – pure C# simulation (no Godot), default JSON data in `src/Wdid.Core/Data`.
- `src/Wdid.Judgment` – reusable action log + judgment rules.
- `tests/` – xUnit tests. `tools/Wdid.SimRunner` – headless scripted runs. `scripts/` – SimRunner scripts and the Godot check script.
- `godot/` – Godot 4.7.2 .NET project (presentation only).

## Build & test
```bash
dotnet build WhatDidIDo.sln
dotnet test WhatDidIDo.sln
./scripts/godot-check.sh        # headless C# build + Godot import + smoke, menu, sound and 6-minute soak test (fails on ERROR/FATAL/leak);
                                # the soak takes turns with chaotic.json, chaotic-role.json and conductor-role.json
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
the dream collapses, then they get chased again, hide and finish), `speedrun.json` (runs, bends and never hides: must not
finish any layer), `fail-minigame.json` (spotted, hides, fails one calm-down game,
wins one), `caught-then-careful.json` (careless until the dream collapses, careful afterwards — must not collapse again),
`run-through-cafe.json` (context demo), `idle.json`, `careful-layers.json` (the careful player all the way down: three
layers, descending in between), `careful-role.json` (careful as the waiter: changes unseen, serves every guest who asks),
`chaotic-role.json` (the waiter who runs, steals in view and ignores guests), `careful-role-layers.json` (careful with
roles through all three layers), `careful-routed.json` (careful without a role on careful-role's own station routing and
hand-over timing: what the role itself saves), `conductor-role.json` (careful as the conductor: changes unseen in the phone
booth, walks through the gate without a ticket, serves a passenger, hands over). The Godot smoke scenario lives in `godot/Tests/smoke_script.json`
and is also replayed by `dotnet test`.

Role steps: `"action": "changeRole"`, `"wait": "role"` (`"value"`: a role id or `"none"`), `"action": "autoDuties"`
(`"value": "serve"` walks to whoever asks and serves them with E, then resumes the last walk; `"off"` ignores requests) and
`"wait": "unwatched"` (no Projection sees the player's spot now, nor will along its path within `"amount"` seconds — for a
change nobody may see).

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
tension, chase speed (4.6 / 5.0 / 5.4 tiles/s), extra watchers placed from data, and how strange the picture looks. Layer 1 is the base balance exactly.
- Finish the mission, press **Enter**: one layer deeper — new seed, fresh town, the mission from its
  first step. Finishing layer 3 wins the dream.
- The first collapse in a layer rewinds the step as always; the second one in the same stay throws you up one layer,
  where the mission starts again (`collapsesToKick` per layer); in the first layer, the layer starts over.
- `pressure` in `balance.json` holds the sprint and recovery time, the blackout, and whether a hostile dream blocks the
  mission and a collapse returns the Projections. Data without that block plays by the old rules.
- Every layer has one rule of its own, never announced in the game. Layer 1: a Bend within `bendShockHearingRadius` (3)
  tiles shocks whoever hears it. Layer 2: the kitchen cabinet does not bend (`bendProof`), so the chef's key is needed,
  and the chef watches the café most of the time: easy to pick from behind for a waiter. Layer 3: Projections with a
  lantern hunt; their rounds lead between zones and into hiding places (`"inspect"` on a routine step in `changedNpcs`).
- One run is one state, one action log and one recording however deep it goes; the descent is a recorded command.
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/careful-layers.json --quiet --every 30
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/human.json --layer 2 --quiet
```
SimRunner ends with one line per stay in a layer (time, first hostile, episodes, collapses, anomalies) and its verdict. A
script that is thrown out of a layer stops there (`THROWN OUT`); that is an outcome, not a failed wait.

## The train
`train` in `mission_briefcase.json` names the zone, the riders and the seconds for arriving, leaving and the doors. The arrival is
the end of the wait before it, so the train stands exactly while it can be boarded. While it is away its riders are not in
the world (`WorldState.Riding`); whoever is on the rails when it moves is set down on the platform. Without that block the
train is simply there or not, as in old recordings.

## Hints
After every loss the blackout shows two lines. The first says what turned the dream: the `lossText` (`norms.json`) of the
noticed act that weighed most in the last hostile episode, or `nothingNoticed` when a hunter simply found the player. The
second is a hint from `src/Wdid.Core/Data/hints.json` (optional; without it the dream stays silent): per cause a clear
nudge, then the plain rule. `HintChooser` reads the cause from the action log: the act that turned the town (a Bend, a
change of clothes, an ignored bell, a jumped or dodged gate, a cut queue, a uniform out of place), then a player who never
hid while hunted, who ran out of breath in the open, who never tried a uniform, and last the general `watched`. No line
comes twice while there is a new one, and a cause goes quiet once the player has done the thing, but no loss goes without a
hint: when nothing new is left, the plain rule of the main cause is said again. The blackout lasts `seconds` (6) for a
hint; after 1.5 s **E**, **Space** or **Enter** ends it (`onlyActKeysClose`; a
walking key does not). With `fitsLoss` the hint is about the act the first line names. SimRunner prints the lines a run got.

## The verdict
After every layer the dream judges that stay from its part of the action log (`src/Wdid.Core/Data/verdicts.json`: rules
that score noticed acts, hostile episodes and collapses, and four tiers from "The dream barely noticed you" to "The dream
found you disturbing"). The verdict travels down (`verdictCarry` in `layers.json`): a clean one keeps a watcher away and
slows suspicion in the next layer, a bad one makes everyone start on edge, speeds suspicion up and adds a reserve watcher.
Being thrown out carries nothing. After layer 3 the final screen stamps the verdict on the whole
descent, with a card per layer, a title from `titles.json` (the first whose conditions on the log fit) and the next goal. The
best time and verdict per layer and overall are kept in `user://records.json`; delete it to start over. To see what a history does to a layer:
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json --layer 3 --carry unnoticed --quiet
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json --layer 3 --carry curious --quiet
```

## Roles
`src/Wdid.Core/Data/roles.json` (optional; data without it has no roles) defines roles the player can wear: the **waiter**
(uniform in the café restroom; home zones café, queue, kitchen, restroom) and the **conductor** (uniform in the phone
booth on the street by the station — no hiding spot in the station itself is ever unwatched; home zones station hall,
gates, platform, train).
- Hidden at a uniform spot, `changeRole` (**E** while hidden) puts the uniform on; the same at any uniform spot takes it
  off. A change takes `changeSeconds` (1.5 s); leaving the spot, being forced out or a collapse cancels it.
- In its home zones a role's `overrides` replace the base score of matching norm entries: for the waiter walking into
  and being in the kitchen, cutting the queue, taking things in the café and hovering around people are normal; for the
  conductor passing the gates without a ticket, walking against the crowd and hovering are, and the hand-over weighs 0.2
  instead of 0.6. Running, Bend, pickpocketing and opening the cabinet stay as strange as ever. Outside its home zones a
  role gives nothing, and entering a zone in it is the act `out_of_role_zone` (0.3), once per zone and stay in a layer.
- A uniform must hang where it is of use: `opens` names the zones a role is the way into (kitchen; platform and train), and
  the validator refuses a uniform spot, in any layer, that can only be reached through them. Tests check that each spot has
  moments when nobody watches it.
- Hiding doesn't hide the change: whoever sees the spot when it completes sees `change_clothes` (0.8, so a clear view
  shocks) and **knows the disguise** for the rest of the layer. Such an NPC judges every act by the player's own norms
  and gains `knownDisguiseGainMultiplier` (×2) from it while a role is worn. Knowing doesn't spread: alarms and gossip
  pass on suspicion, not the truth.
- A role is part of the state and of the step-start snapshot (a collapse puts back what was worn when the step began).
  Every act records the worn role, so the summary's replayed judgement matches the live one. Runs without a role save,
  hash and replay exactly as before.
- **Duties** (`duty` in `roles.json`): in its home zones a role's `requesters` (café guests for the waiter, passengers
  for the conductor) ask for service when they see the player close by (`requestRadius` 4 tiles, `requestChancePerSecond`
  1 per second; only friendly or uneasy guests who don't know the disguise). Walk up and press **E** within
  `serveRange` (1.2): serving takes `serveSeconds` (1 s) standing still and is never strange. Not served within `seconds`
  (8 s) and it becomes the act `ignore_duty` (norm `duty`, 0.4), which the guest always perceives, wherever they look.
  One request at a time, then `cooldownSeconds` (20 s) of peace; a collapse drops an open request.
- **Real staff** (barista, chef and kitchen porter for the waiter; the gate and station guards for the conductor) gain
  `realStaffGainMultiplier` (×1.5) from every act that is still strange for the role (they know the job), and notice an
  ignored duty in range and line of sight whichever way they face. A real colleague who also knows the disguise gains ×2 × 1.5.
- **Deeper layers** change the cost through a `roles` block per layer in `layers.json`: duty time 8 / 6 / 4 s, cooldown
  20 / 15 / 10 s, real-staff multiplier 1.5 / 1.75 / 2.0, the uniforms hang elsewhere (layer 2: waiter at the phone
  booth, conductor in the eastern bush of the park; layer 3: waiter in the middle bush, conductor at the phone booth) and more
  Projections are real staff (the kitchen-door watcher, and in layer 3 the train's conductor). Layer 1 has no `roles`
  block — the validator keeps it the base balance.
- The summary counts the roles worn and the duties served and missed (SimRunner prints them per layer when used); the
  end-of-layer screen shows them as a line, and the final screen adds the role and duties to each layer's verdict.
- **Views** read `RoleReadout` (Core, updated once per tick like `NoticeReadout`, nothing added to the state): the worn
  role, a change in progress at its spot, the open request (time left, age, serving), how the last one ended and who is
  real staff of which role. `UniformPainter` draws the uniforms, `RoleView` the map markers, `RoleBadge` the HUD badge.

## Recording real play
Every run in the game is recorded — seed, data version and every command with its tick — and saved to
`user://recordings/run-<date>_<time>.json` when the mission ends and on restart or quit. **F9** saves it at once and renames it to
`kept-…json`: the released game deletes automatic recordings beyond the newest 20, never a kept one. In the editor and in
debug builds all of them stay. Both use the same folder, so a released game played on a developer's machine tidies up there, too:
copy playtests worth keeping to `playtests/`.
On Windows `user://` is under `%APPDATA%\Godot\app_userdata\` (the game prints the exact path in its output every time it
saves). Replay one exactly, with the suspicion account:
```bash
dotnet run --project tools/Wdid.SimRunner -- --replay "path/to/run-2026-11-07_14-03-22.json" --timeline
```
The replay must end in the recorded state (same tick, state hash and counters) or SimRunner exits with 1. Recordings
store the build (git commit) they were made with; a mismatch says `recorded on build X, running Y` when they differ. It needs the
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
`playtests/2026-11-14` are balance tests this way (`PlaytestBalanceTests`, without the P1 pressure rules, under which the
same keys would be another walk): normal play turns the dream hostile about once,
rude play several NPCs, careful play nobody. Runs recorded before a rule change in *code* (here: the fare-dodge fix) no
longer replay exactly; the report says so and measures against today's code with the recorded data.

## Sound
Every sound except the music is made in code when the game starts (`godot/Scripts/Sound/`: `SoundRecipes` and `BedRecipes` are the ones to tune).
Measure them all, and write them as WAV files to a folder outside the repo:
```bash
godot --headless --path godot res://Tests/SoundCheck.tscn -- --export path/to/folder
```
A 71 s tour with picture and sound (title, careful play, noticed, a chase, a collapse, the train, the stamp):
```bash
godot --path godot --resolution 1280x720 --fixed-fps 30 --write-movie path/to/tour.avi res://Tests/WorldShots.tscn -- --set r5-movie
```
Add `--audio-driver Dummy` to any tool that should stay quiet.

**Music** (made with ElevenMusic): `Song.cs` has the four files, where each begins, where it goes on at its end and how loud it is; `MusicPlayer.cs`
fades between them and brings the chase in on the beat. The options turn off the music alone or all sound. `SoundCheck`
measures the loop points and the level against the effects. An 83 s tour of all the music, the last seconds without it:
```bash
godot --path godot --resolution 1280x720 --fixed-fps 30 --write-movie path/to/m1.avi res://Tests/WorldShots.tscn -- --set m1-movie
```
`--set trailer-movie --clip <name>` records one short clip with effects and without music (names: `WorldShots.TrailerClip`; the
frames to cut at are printed). A recording has the size of the project's window, whatever `--resolution` says; for 1080p put
`window/size/window_width_override=1920` and `window/size/window_height_override=1080` under `[display]` in a temporary
`godot/override.cfg`.

`--set start-movie` is a 46 s one of where the songs begin (title, start, chase, calm, layer 2).

## Visual check
Visual check without the editor (needs a display, e.g. Xvfb):
```bash
xvfb-run -a godot --path godot --rendering-driver opengl3 res://Tests/Screenshots.tscn -- --out /tmp/wdid-shots
```
On Windows run the Godot console executable the same way (no Xvfb); `--layer 3` starts in that layer, to see its look. Add `--script scripts/human.json --speed 2` for the
`s2_*` shots (watched, noticed by 1 / 2–3 / 4+, shock, alarm, suspicious, hostile, searching): the notice pulse lasts 0.6 s, so it needs a
watchable speed. Role scripts add `r3_*` close-ups (change progress, uniforms, duty bell / urgent / serving / served /
ignored, badge, "knows" eye, summary): `careful-role.json`, `chaotic-role.json` and `conductor-role.json` together give
every one.

Art-update shots at the game's own zoom (2× art at 720p, 3× at 1080p) → `docs/screenshots/<set>/<shot>-<height>p.png`.
`--set g1` (the world: café, kitchen with the cabinet open, station, platform with and without the train, Tab overview) or
`--set g2` (default, the people: café crowd, kitchen with the chef, station with the inspector, player in each uniform,
overview) or `--set g3` (signals and mood: layers 1/2/3 at the same moment, café crowd with the player, shock + alarm,
hostile chase) or `--set g4` (UI: HUD in play, toasts, mini-game, verdict, kitchen-door chase, layer 2 watched) or `--set p2` (a hint per step, marked hiding places, a
refused change, the cabinet resisting, the hunters) or `--set p2.1` (the loss screens of the newer causes, H too far away,
the hostile panel beside a marked bush, the arrow to the goal) or `--set v1` (the train arriving, standing and leaving, a
set-down, the layer screen, the ending, the final screen; `--set v1-movie` with `--fixed-fps 30 --write-movie ending.avi`
records the ending) or `--set r5` (title, options, pause menu; as JPEG):
```bash
godot --path godot --resolution 1280x720 res://Tests/WorldShots.tscn -- --set g2
godot --path godot --resolution 1920x1080 res://Tests/WorldShots.tscn -- --set g2
```
