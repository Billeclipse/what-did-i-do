# What Did I Do?

A dream-like town where the townspeople (**Projections**) turn hostile when you behave strangely for your current mission.
Hide, calm yourself down with short mini-games, and finish the mission. See `docs/plan.md` for the full design.

## Layout
- `src/Wdid.Core` – pure C# simulation (no Godot), default JSON data in `src/Wdid.Core/Data`.
- `src/Wdid.Judgment` – reusable action log + judgment rules.
- `tests/` – xUnit tests. `tools/Wdid.SimRunner` – headless scripted runs. `scripts/` – SimRunner scripts and the Godot check script.
- `godot/` – Godot 4.7.2 .NET project (presentation only).

## Build & test
```bash
dotnet build WhatDidIDo.sln
dotnet test WhatDidIDo.sln
./scripts/godot-check.sh        # headless Godot import + C# build + smoke test
```

## Headless scripted runs
```bash
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/sneaky.json
dotnet run --project tools/Wdid.SimRunner -- --seed 7 --script scripts/chaotic.json --every 2
```
Options: `--seed N`, `--script file.json`, `--every seconds` (timeline interval), `--data folder` (load JSON overrides), `--quiet`.

## Play
Open `godot/project.godot` in the Godot 4.7.2 **.NET** editor and press Play.

Controls: **WASD** move · **Shift** run · **Space** jump · **E** interact/take · **Q** bend · **H** hide / leave hiding spot.
Mini-games (while hidden): **Space** (Breathe: hold & release in the ring; Kick: press in the zone), **1–4** or arrows (Totem).
After the mission: **R** to play again.
