# Decisions log

Format: date — decision. *Reason.* Alternatives considered.

## 2026-11-04 — M1 scaffold
- **FluentAssertions pinned to 6.12.0.** *v7/v8 changed licensing (v8 is commercial); 6.12 is Apache-2.0 and sufficient.* Alt: plain xUnit asserts.
- **Godot project is not in the root `WhatDidIDo.sln`; it has its own `godot/WhatDidIDo.Godot.sln`.** *The root solution then builds/tests without
  the Godot SDK, and the Godot editor finds the solution named after `dotnet/project/assembly_name` next to `project.godot`.* Alt: one solution for everything.
- **Godot C# namespace is `Wdid.Presentation`, not `Wdid.Godot`.** *A namespace ending in `Godot` shadows the engine's `Godot` namespace inside it.*
- **Renderer: GL Compatibility.** *2D placeholder visuals; widest GPU support on Windows; runs headless in the cloud.* Alt: Forward+.
- **Shared `Directory.Build.props`** sets LangVersion latest, Nullable, ImplicitUsings, Deterministic for every project, Godot included.
  Core and Judgment additionally use `TreatWarningsAsErrors`.
- **Default JSON data is both embedded in `Wdid.Core.dll` and copied to the output folder.** *Embedding means Godot (editor and exported builds)
  never needs file paths; the copied files make it easy to inspect values and to load overrides from a folder.*
- **`scripts/godot-check.sh`** wraps the three headless Godot commands of plan §6 and fails on any `ERROR:`/`SCRIPT ERROR:` line or a missing
  `SMOKE TEST PASSED`.
