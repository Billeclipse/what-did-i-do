# Progress

| Milestone | Status |
| --- | --- |
| M1 – Scaffold | ✅ done |
| M2 – World & judgment foundation | ⏳ next |
| M3 – Norms, perception & suspicion | — |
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
