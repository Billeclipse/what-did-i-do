# What Did I Do? — art update: CC0 pixel art (the Stop Playing GOD! way)

Status: proposal, 2026-12-14. Same approach as Stop Playing GOD! v0.3 (its D89–D94, `design-v0.3.md` Part A,
`art-inventory.md`, `credits.md`): free **CC0 pixel art from Kenney**, added in phases G0 → G4, presentation only.
**Replaces milestone R4 ("code-drawn noir") of `docs/GDD-roles.md`.** R5 (procedural audio) and R6 (release) stay.

## A1. Goals
- The game looks like a game in a screenshot or GIF (today it is coloured circles and rectangles).
- Every readability cue from S2 and R3 stays at least as visible: watched ring, edge glow, suspicion arcs, "?"/"!",
  notice pulses, alarm lines, last-known-position markers, uniforms, role badge, duty bell, "knows" eye.
- **No Core change.** Every SimRunner script prints byte-identical output; recordings still replay; soak stays at
  0 bytes per frame.

## A2. Which art (candidates — checked against the real zips in G0)
One family, one 16 × 16 grid, never mixed with another style.
- **Kenney RPG Urban Pack** (CC0, 16 × 16, 480+ tiles): roads, buildings, vehicles, details, and 6 characters in four
  directions with walk animations → street, park, station exterior, people.
- **Kenney Roguelike Indoor pack** (CC0): furniture and interiors → café tables, counter, kitchen, restroom.
- **Kenney Roguelike Modern City pack** (CC0, 1,000+ tiles) → extra urban detail if the Urban Pack lacks pieces.
- **Kenney Roguelike Characters** (CC0, layered clothes — *to confirm* that it fits and has apron/cap-like pieces) →
  variety for 25+ projections and the two uniforms.
- **Kenney Emotes Pack**, **Pixel UI pack**, **KenPixel font** → the same UI/emote set Stop Playing GOD! uses.
- Fallbacks: code-drawn pieces in the pack's palette for anything missing (as SPG generated its fire/water tiles);
  uniforms stay code-drawn overlays if no sprite fits.
- Fit check: the game's tile is 32 px (`Palette.Tile`), so 16 px art at an **integer 2×** fills one tile exactly.

## A3. Game thing → picture (filled in by G0's `docs/art-inventory.md`, 2026-12-15)
| Game thing | Picture | Notes |
| --- | --- | --- |
| Zones (café, queue, kitchen, restroom, street, alley, park, station, gates, platform, train) | floor tiles per zone | wood café, tiled kitchen/restroom, stone station, asphalt street, grass park, platform edge line |
| Walls, doors, windows | wall/door tiles | 1-tile doors must still read as doors |
| Props (tables, counter, cabinet, stove, kiosk, phone booth, benches, gate barriers, bushes, trees, water) | furniture / urban sprites | locked vs unlocked cabinet distinct |
| Player | a character sprite + soft outline | must never be confused with an NPC |
| Projections (NPCs) | character sprites, varied by tint/palette | mood stays shown by S2 arcs, rings and "?"/"!" (not by body colour any more) |
| Uniforms (waiter, conductor) | sprite pieces or code-drawn overlay | on the player and on real staff |
| Vision cones | the sim's exact cone polygons | see A4 |
| Emotes ("?", "!", duty bell, "knows" eye) | Emotes Pack balloons where they fit | keep code-drawn where no balloon fits |
| HUD, summary, verdict, mini-games | Pixel UI pack 9-slices, KenPixel for titles/numbers | default font for running text (KenPixel has no lowercase) |

## A4. Dream mood (decide in G0 from screenshots)
- **Option A — "dream at dusk":** pixel map dimmed by a per-layer tint (layer 1 warm, layer 2 cold blue, layer 3
  desaturated with red accents); vision cones drawn as soft light from the sim's polygons. Keeps the noir idea.
- **Option B — plain daylight:** full-colour pixel map like Stop Playing GOD!, cones as translucent overlays.
- Never use Godot Light2D occlusion for cones: it would differ from what perception uses.
- The existing distortion shader stays for deeper layers.

## A5. Camera and scale
- Nearest filtering, 2D pixel snapping, integer zoom (2× = one art pixel per 2 screen pixels per tile).
- Camera follows the player; **Tab** (held) shows the whole map (fit). Zoom `floor(height / 360)`: 2× at 720p, 3× at 1080p (decided 2026-12-15, built in G1).

## A6. Art rules (CLAUDE.md change)
- Rule "code-drawn visuals only, no binary art" (R0) becomes **"CC0 art only, with licences and credits"**, as in
  Stop Playing GOD!.
- Only the PNGs actually used go under `godot/assets/<pack>/`, each with its `License.txt`; `docs/credits.md` lists
  pack, author, version, source URL and licence; total < 5 MB (10 MB since M1, for the music).
- Packs are downloaded outside the repo (Stop Playing GOD!: kenney.nl refused scripted downloads, OpenGameArt worked;
  or download by hand into e.g. `C:\dev\wdid-art-source\`).
- README licence line: code MIT, art CC0 by Kenney (see credits).

## A7. Phases (one commit each, all checks green)
- **G0 — art spike:** get the packs, write `docs/art-inventory.md` (every game thing → sprite index, status OK / TINT
  ONLY / NEEDS TWO PIECES / MISSING + fill), a dev-only spike scene drawing a real Core state, screenshots of
  Option A and B at 1280 × 720 and 1920 × 1080, zoom decision. No game-view change.
- **G1 — the world:** floors, walls, doors, props; `SpriteCatalog` maps game things to pictures. *(Done 2026-12-15.)*
- **G2 — the people:** player, projections (variety by tint/palette shader), real staff and uniforms. *(Done 2026-12-15: G2a people, G2b world polish.)*
- **G3 — signals and effects:** emotes, pulses, alarm lines, cones and per-layer mood on the new look. *(Done 2026-12-21.)*
- **G4 — UI skin:** HUD, role badge, summary/verdict, mini-game overlays in Pixel UI + KenPixel. *(Done 2026-12-21, with signs and a declutter of the marks.)*

## A8. Acceptance
1. All SimRunner scripts × seeds 1–5, 7 byte-identical to before G0; recordings replay as before.
2. Soak: 0 managed bytes per frame; no orphan nodes.
3. One screenshot per S2/R3 readability element, each still clearly visible (distinct images).
4. `godot/assets/` < 5 MB (10 MB since M1), every pack has its licence file and a `docs/credits.md` row.
5. Human check: in a playtest you can tell the player, who is watching, who knows your disguise and an open duty
   apart at a glance.

## A9. Open questions
- ~~Option A (dusk + light cones) or B (daylight)?~~ **Decided 2026-12-15: option A, dusk** (owner, from the G0 screenshots): max/lighten cone light with a brightness cap, ambient never below ~40–50 %, people above the darkness with an outline.
- Which character set gives enough modern people and uniform pieces? → G0.
- Order vs. the roles playtest gate (R3): art is presentation only, so it can run before or after; one session per
  folder either way.
