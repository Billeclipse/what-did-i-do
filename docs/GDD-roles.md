# What Did I Do? — GDD: the "Roles" update (v0.2 demo)

Status: confirmed in design interview, 2026-12-10. Defaults chosen by Claude (not asked) are marked **[default]**:
change them freely before implementation. Current state: `docs/progress.md`. Decisions: `docs/decisions.md`.

## 1. Summary
You can now *become* someone in the dream. Pick up a uniform, change while hidden, and as a **Waiter** the kitchen
and the counter are yours; as a **Conductor** the ticket gate and the passengers are. But a role comes with duties,
the real staff eye the new colleague, and anyone who saw you change knows the truth. The update ends in a
**showable demo**: code-drawn noir look, a minimal sound set, a public repo and an itch.io build.

## 2. Goals & non-goals
**Goals**
- Make the premise ("strange *for who you are and what you're doing*") playable through roles.
- Give careful play a *clever* route, not only a slow one: careful + role ≈ 40 s vs 53.6 s today, still 0 hostile.
- A demo a stranger can download and understand in 2 minutes: noir look, sound, README with GIF.

**Non-goals (this update)**
- More than 2 roles; roles in other missions; crew members; kick/time dilation; replay viewer.
- Online features, paid assets, music score, gamepad support, localisation.
- Changing existing balance: all current scripts and playtest balance tests must stay as they are (roles are opt-in).

## 3. Core loop (with roles)
1. Read the step: what's strange *here, for me*?
2. Choose: do it as yourself (risky), or find a uniform → hide → change → do it as staff.
3. While in role: keep up the duties (serve the customer who waves), avoid the real staff's eyes, avoid the people who
   saw you change.
4. Finish the step, change back (or keep the role if it still fits), continue. Verdict at the end of each layer.

## 4. Detailed spec

### 4.1 Roles (data: new `roles.json`, overrides in `norms.json`)
| | Waiter | Conductor |
| --- | --- | --- |
| Home zones | café, kitchen | station, platform, train |
| Uniform (layer 1) **[default]** | apron in a locker in the café restroom (existing hiding spot) | cap + jacket in the station lost-and-found, next to the phone booth (new hiding spot if needed) |
| Becomes normal (weight → 0) **[default]** | entering the staff-only kitchen, standing behind the counter, passing the queue, carrying items in the café | passing the ticket gate without a ticket (`dodge_fare`), standing on the platform edge, taking an item from a passenger (hand-over weight 0.7 → 0.2) |
| Still strange | running, Bend, pickpocketing (unchanged weights) | running, Bend, pickpocketing |
| Newly strange **[default]** | sitting at a customer table (0.6) | sitting on a bench (0.4) |
| Out of zone **[default]** | wearing it outside café/kitchen: 0.3 per entry | wearing it outside station/platform/train: 0.3 per entry |
| Real staff | the barista/waiters and the chef | the ticket inspector and any platform staff |

- The locked cabinet **still needs the chef's key or Bend**: the waiter role makes *being* in the kitchen normal, not opening
  the cabinet. (Keeps the step's tension; the chef as real staff is the waiter's main threat.)
- One role at a time. Wearing a role is part of the player state and the step-start snapshot (a collapse rewinds it).

### 4.2 Getting and dropping a role
- Walk to the uniform spot, hide there (existing hiding), press **E** to change **[default key]**; changing takes **1.5 s**
  **[default]**; E again while hidden at any uniform spot takes the role off (also 1.5 s).
- Changing while any NPC sees you (perception at the moment the change completes): a heavy act (weight **0.8**,
  uses the existing witness shock) **and** that NPC gets a permanent `KnowsDisguise` flag for this layer.
- The role lasts until you take it off or a collapse rewinds the step. No timer.

### 4.3 Exposure
- An NPC with `KnowsDisguise` judges you by your **own** norms (the role gives nothing in front of them) and every act
  they perceive counts **×2**. It does **not** spread by gossip (decided).
- HUD: a small eye icon above every NPC that knows.

### 4.4 Duties
- While in role, a nearby customer (waiter) or passenger (conductor) within **4 tiles** who sees you may raise a request
  (wave + bell sound). Serve it with **E** next to them (≤ 1.2 tiles) within the duty time.
- Duty time per layer: **8 s / 6 s / 4 s**; at most one open request; cooldown after a request **20 s / 15 s / 10 s**
  (layers.json).
- Missing it is the act `ignore_duty` (weight **0.4**), perceived normally (the requester always perceives it).
- Serving takes **1 s** and is never strange.

### 4.5 Real staff
- Real staff of your current role gain suspicion from your acts **×1.5 / ×1.75 / ×2.0** per layer and always perceive
  `ignore_duty` if they can see you.
- They are fooled otherwise (they don't see through you unless they saw you change).

### 4.6 Layers
- `layers.json` gains per-layer: duty time, duty cooldown, real-staff multiplier, uniform spots
  (different positions in layers 2 and 3).
- The verdict counts `ignore_duty` like any noticed act; the summary adds lines: roles worn, duties served/missed.

### 4.7 Presentation: code-drawn noir
*Replaced by `docs/design-art.md` (CC0 pixel art, G0–G4); kept here for the record. Its cone-as-light idea lives on as
design-art option A.*

- Dark map (near-black base; zones as faint outlines/tints), **vision cones as the light**: draw the sim's exact cone
  polygons (from `VisionConeBuilder`) as soft additive light. *Do not* use Godot Light2D occlusion for the cones;
  it would diverge from what perception actually uses.
- Player, NPCs, props stay readable: thin bright outlines on dark; the player has a soft personal glow.
- Camera follows the player at about **2× the current zoom** **[default]**; hold **Tab** for the full-map overview.
- Palette per layer **[default]**: layer 1 warm sepia, layer 2 cold blue, layer 3 desaturated with red accents.
- Uniforms drawn in code: apron shape (waiter), cap brim (conductor) on the player and on real staff.
- Keep all S2 readability (rings, arcs, "?"/"!", pulses, edge glow) and re-tune its colours for the dark background.

### 4.8 Audio (minimal, procedural)
- **Generated in code at startup** **[default]** (AudioStreamWAV built from simple synth/noise), so no binary assets are
  committed (repo rule). ~9 sounds: footstep, run footstep, noticed sting, alarm, tension drone (pitch/volume follow
  tension), changing clothes, duty bell, mini-game win / fail, layer descent.
- Master volume + mute in a small options overlay (Esc).

### 4.9 Controls
- Keyboard as today (WASD, Shift run, Space jump, E interact/change/serve, Q bend, H hide, R restart, F9 save recording),
  plus **Tab** overview, **Esc** options. Gamepad out of scope.

### 4.10 Release
- Repo goes **public**: secrets/history audit, LICENSE **[default: MIT for code]**, README with GIF, controls, how to build.
- **itch.io**: Windows zip (Godot .NET export), page with GIF and 2–3 screenshots. Upload manually **[default]**.
- **GitHub Release** with the same zip.
- **Web: dropped (2026-12-22, `docs/decisions.md`):** Godot 4.7 cannot export C# projects to the web. ~~**2-hour spike** first. Godot 4 C# web export was still experimental in 2026. If Godot 4.7.2 .NET can
  export a working web build, publish it on Pages; otherwise Pages hosts a small landing page (GIF + itch/Release links) and
  web is retried later. If Stop Playing GOD! already has a working Godot .NET web pipeline, reuse it.~~

## 5. Acceptance criteria (numeric)
Measured with SimRunner / tests on seeds 1–5 and 7 unless noted.
1. **Role payoff:** new `scripts/careful-role.json` finishes layer 1 in **≤ 42 s** with **0 hostile** episodes.
2. **No free pass:** new `scripts/chaotic-role.json` (careless play in a role) reaches the first hostile in **≤ 60 s**.
3. **Exposure:** changing in view of an NPC sets `KnowsDisguise`, applies a shock (suspicion ≥ 0.5) and doubles that
   NPC's gains (unit tests).
4. **Duties:** an unserved request becomes `ignore_duty` after exactly the layer's duty time (8/6/4 s) (unit tests).
5. **Real staff:** gain multiplier 1.5/1.75/2.0 per layer (unit tests).
6. **No regressions:** every existing script and `PlaytestBalanceTests` unchanged; recordings from 2026-11-14 still replay.
7. **Layers:** a careful-with-roles route through all 3 layers finishes with **≤ 1 hostile episode in total**.
8. **Determinism:** same seed + commands = same state with roles; WorldState with a role round-trips through JSON.
9. **Performance:** soak test **0 bytes/frame** with the noir view; frame time p95 **< 16.7 ms** in the soak on the dev machine.
10. **Demo:** a fresh Windows machine runs the itch.io zip without installing .NET (self-contained export).
11. **Readability gate (human):** in your playtest you can tell, without looking for it, who knows your disguise and
    when a duty is open.

## 6. Risks & open questions
- **Roles as the dominant strategy:** if careful+role is too strong, careful-without-role becomes pointless. Watch the
  40 s target, not lower.
- **Noir readability:** a dark map can hide exactly what S2 made readable. Gate: S2 indicators stay at least as visible.
- ~~**C# web export** may not work in 4.7.2 (spike + fallback planned).~~ It does not; dropped.
- **Procedural audio quality** may sound cheap; fallback: CC0 sounds with a license file, which needs a repo-rule change.
- **Repo rule update:** CLAUDE.md says "placeholder visuals only"; the noir look is code-drawn, so it fits, but update the
  wording to "code-drawn visuals only, no binary art".
- Open: license choice (MIT default), itch.io page name/price (free default), whether the 3-layer playtest from
  2026-11-25 is done before or after this update (recommended: run it during R3's gate).

## 7. Implementation order (each a commit, all checks green)
- **R0 — Go-public prep (S):** secrets/history audit, LICENSE, CLAUDE.md wording, README skeleton.
- **R1 — Roles core (M):** `roles.json`, norm overrides, uniform spots, `ChangeRole` command, `KnowsDisguise`, ×2,
  snapshot/round-trip, validator rules, tests.
- **R2 — Duties, real staff, layers (M):** requests, `ignore_duty`, multipliers, layers.json values, scripts
  `careful-role.json` / `chaotic-role.json`, balance targets 1, 2, 7 as tests.
- **R3 — Role views (S–M):** uniforms drawn, role badge, duty indicator + bell, "knows" eye icon, verdict lines.
  **→ Playtest gate:** you play 2–3 recorded runs with roles before presentation work.
- ~~**R4 — Noir presentation (M):** dark map, cones as light from the sim's polygons, follow camera + Tab overview,
  palette per layer, S2 colours re-tuned.~~ **Replaced (2026-12-15) by `docs/design-art.md`:** CC0 pixel art in phases
  G0–G4; its option A ("dream at dusk", cones as light) carries R4's noir idea over to the pixel art.
- **R5 — Procedural audio + options (S–M).**
- **R6 — Release (M):** Windows self-contained export (`scripts/build-release.ps1`), ~~web~~ (dropped),
  GitHub Release, itch page assets (GIF, screenshots).

## 8. Claude Code prompt (one milestone per session)
Model: Opus or Sonnet on **High** for R1–R2, **Medium** for R0 and R3–R6. One session per milestone, one session per folder.

```
Read docs/GDD-roles.md (the Roles update) and docs/progress.md first; follow CLAUDE.md.
Do milestone R<N> only, as specified in section 7 of the GDD, meeting the acceptance criteria
it touches (section 5). Defaults marked [default] may be adjusted if implementation shows a
better choice: log it in docs/decisions.md. Don't change existing balance values; all existing
scripts and PlaytestBalanceTests must stay green. Full verify per CLAUDE.md, update README /
progress / decisions, one commit, push. Report what you built, the numbers, and anything you
had to decide. Then stop.
```
