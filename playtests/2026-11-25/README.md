# Playtest 3 — all three dream layers (2026-11-25)

`data/` is the game data these runs are played with (commit 9597971, including `layers.json` and `verdicts.json`), so
the recordings stay replayable exactly after balance moves on.

## The runs
1. **normal.json** — play all three layers the way you normally would.
2. **caught-once.json** — get caught once in layer 1 (let the dream collapse once), then play carefully the rest of the
   way down.

In layer 3, note whether you spot the waiter by the kitchen door before he spots you.

## Saving a recording
Press **F9** on the final screen after layer 3 (the game also saves when you quit or restart). Recordings land in
`%APPDATA%\Godot\app_userdata\What Did I Do-\recordings\run-<timestamp>.json`; copy each into this folder under the
name above. Check one with:

```
dotnet run --project tools/Wdid.SimRunner -- --replay playtests/2026-11-25/normal.json
```
