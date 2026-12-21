# Art inventory — G0 (design-art A3 checked against the real files)

Checked on 2026-12-15 against the downloaded packs (see `docs/credits.md`). The packs stay outside the repo in
`C:\dev\wdid-art-source\` (zips in `zips\`); only the sheets the art spike draws are under `godot/assets/`.

**How to read the indices.** Every pack is a sheet of 16 × 16 tiles; an index *n* is column `n % columns`, row
`n / columns`, counted from 0.

| Tag | Pack | Sheet | Columns × rows | Spacing |
| --- | --- | --- | --- | --- |
| **CITY** | Roguelike Modern City | `Spritesheet/roguelikeCity_magenta.png` † | 37 × 28 | 1 px |
| **IND** | Roguelike Indoor | `Spritesheet/roguelikeIndoor_transparent.png` | 27 × 18 | 1 px |
| **CHR** | Roguelike Characters | `Spritesheet/roguelikeChar_transparent.png` | 54 × 12 | 1 px |
| **URB** | RPG Urban Pack | `Tilemap/tilemap_packed.png` | 27 × 18 | none |

† The City zip has its two sheet names swapped: `roguelikeCity_magenta.png` is the one with real transparency (RGBA),
`roguelikeCity_transparent.png` has the magenta background (RGB). The other packs are labelled correctly.

**Status:** **OK** = a sprite exists · **TINT ONLY** = an existing sprite with a colour/scale/rotation change ·
**NEEDS TWO PIECES** = composed from several sprites · **MISSING** = nothing in the packs; the fill is given.

## A3 rows

| Game thing | Sprite(s) | Status | Fill / note |
| --- | --- | --- | --- |
| Zone floor: café (wood) | CITY 169 / 170 light planks | OK | |
| Zone floor: café queue | CITY 706 tan pavers | OK | a different floor marks the queue, as today's lighter tint does |
| Zone floor: kitchen | CITY 709 pale blue tiles | OK | |
| Zone floor: restroom | CITY 710 pale blue tiles (other cut) | OK | |
| Zone floor: street | CITY 704 grey pavers | OK | |
| Zone floor: service alley | CITY 714 plain asphalt | OK | |
| Zone floor: park | CITY 888 / 889 grass; dirt paths 892, grass-dirt edges 925–1018 | OK | |
| Zone floor: station hall | CITY 703 grey-green pavers | OK | |
| Zone floor: station gates | CITY 16 light concrete slab | OK | the slab's frame shows a grid; CITY 17–23 are frameless variants for G1 |
| Zone floor: platform | CITY 13 dark slab; **edge row** CITY 751 (asphalt with a yellow line) | OK | |
| Zone floor: train (track) | CITY 714 asphalt + two code-drawn rails | NEEDS TWO PIECES | no rails in any pack |
| Walls | CITY 186 red brick (café block), 190 grey brick (everything else); also 185–196 / 222–233 / 259–270 brick and stone façades, 8–12 / 45–49 grey roof slabs, 0–7 red roofs | OK, but see note | **Note for G1:** the brick tiles are *façades* (front view, with drainpipes at the sides), so a wall several tiles thick reads striped (`b-day-*`). G1: façade only on a wall's south face, roof/slab tiles (CITY 8–12) on its top and interior |
| Doors | café/kitchen CITY 982 wooden door; restroom 1019; station CITY 800 glass door; more: 985 (green), 801–802, 837–950 glass, 988–1029 | OK | front-view doors: read as doors in a horizontal wall; a door in a vertical wall (kitchen `K` at 19,3) still reads, but G1 may want a rotated threshold |
| Windows | CITY 581–585, 618–622, 655–659 wood; 692–696, 729–733 grey; shop glass 345, 382, 234–314 | OK | none drawn yet (the level has no window tiles); decoration only, G1's choice |
| Café table (furniture `T`) | IND 59 square table; also 58, 60 (round), 85–87, 0–7 long tables | OK | |
| Chairs (decoration) | IND 54–57, 81–84, 108–111, 135–138 | OK | the level has no chair tiles; drawn only if G1 adds decoration that is not a Core tile |
| Counter (`C`) | IND 325 wood counter with a grey top; 324–327, 351–354, 405–408, 413–414, 440–441 for ends and variants | OK | the order point (prop `counter`) keeps today's "ORDER" label or a G3 emote |
| Kitchen: stove, sink, fridge | IND 392 / 393 / 419 stove; 332 / 359 / 386 sink in a counter; 241 + 268 fridge (2 tiles) | OK | the kitchen has no such tiles in Core; decoration only |
| Cabinet — locked / unlocked | IND 363 tall wooden cupboard (also 364, 390–391, 417–418) | TINT ONLY | locked: the cupboard + a code-drawn brass lock; unlocked: the cupboard darkened, no lock (`a/b-*`). No open-door frame exists |
| Restroom (hiding spot) | IND 416 / 443 toilet | OK | |
| Phone booth (hiding spot) | CITY 282 glass booth tinted red (208 / 245 / 282 are its parts) | TINT ONLY | no red phone box; the red-tinted glass booth reads as one at 2× |
| Bushes (hiding spots) and hedge | CITY 512 round bush (also 513 autumn, 514); hedge = 888 grass + 512 | NEEDS TWO PIECES | |
| Trees | CITY 438 round tree (also 401–406 / 475–480 potted and conifers, 549–554 young) | OK | |
| Water (pond) | CITY 174–176 / 211–213 / 248–250 pond edges with a stone rim | NEEDS TWO PIECES | **the pack has no plain water centre** (212 has stones): the spike draws the lower, plain half of 175 twice. G1: a generated 16 px tile in the pack's blues, as Stop Playing GOD! did for its river |
| Benches (park `BB`) | CITY 572 + 573 (two-tile bench), single 570; URB 250 / 381 also exist | OK | the bent bench (Bend) needs a rotation or a code line |
| Kiosk (`X`) | CITY 550 snack cart with awning (549 / 551 variants); market stalls 356–358 / 393–395 | OK | `kiosk_back` hiding spot = the kiosk itself |
| Ticket barrier (`=`) | CITY 209 red-and-white barrier (246 / 283 / 284 lit and yellow variants) | OK | |
| Ticket gate (`g`) | CITY 283 yellow-black barrier | TINT ONLY | no turnstile in any pack; a different barrier colour marks the gate. G1 may draw a code arm on top |
| Street lamps (props) | CITY 599 lamp with arm (600–602, 636–637 posts) | OK | bent lamp = the same sprite rotated (spike: 0.9 rad); its light is G3 |
| Station clock (prop) | — | **MISSING** | code-drawn face in the pack's greys (spike); bent = hands askew |
| Train (present) | CITY 9 grey slab roof + CITY 345 glass every third tile along its lower side | NEEDS TWO PIECES | no train or carriage in any pack (cars and buses only: CITY 623–1033, URB 393–481); reads as a long grey carriage at 2× |
| Train (absent) | track: 714 + code rails | NEEDS TWO PIECES | |
| Platform crowd (hiding spot) | three dimmed URB walkers | NEEDS TWO PIECES | |
| Items: briefcase, kitchen key, newspaper | — | **MISSING** | small code-drawn icons (today's). CITY 493 is a bin bag, not a case; CHR has only weapons and shields |
| Item: cake | IND 98 bun tinted pink | TINT ONLY | |
| Player | an URB walker (6 bodies × 3 frames × 4 directions; side frames flipped for the other side) + a white one-art-pixel outline | OK + outline | outline: the sprite drawn white four times one art pixel out, then the sprite (spike). G2: a real outline shader so the colours stay exact |
| Projections (NPCs) | URB walkers: rows 3k..3k+2 (k = 0–5), columns 23 side / 24 down / 25 up. 0 green-shirt redhead, 1 red-dress redhead, 2 grey-haired, 3 hard hat worker, 4 bald, 5 dark-haired with headband | OK, but only 6 bodies | **25+ projections need variety**: G2 adds a palette-swap shader (hair and clothes, not skin) as in Stop Playing GOD! D92; `Modulate` would tint the skin. Mood is no longer the body colour: rings, arcs and "?"/"!" show it (they already do, `b-day-*`) |
| Projections — the other candidate | CHR layered people: body 0 / 1 (light), 54 / 55, 108 / 109 (darker), 162 (green orc); legs cols 3–4; shirts cols 6–17; hair and beards cols 19–26; hats cols 28–31; full presets col 0–1 rows 5–11 | rejected | front-facing only, no walk frames, squat medieval bodies; the "hats" are helmets, crowns, wizard hats; no cap, no apron (`c-day-*-roguelike-people.png`) |
| Uniform: waiter (apron) | — | **MISSING** | no apron in any pack (CHR has shirts only). Keep R3's code-drawn apron (`UniformPainter`), drawn on the body (spike: 6 px above the feet) — it reads on the URB bodies (`*-3x.png`) |
| Uniform: conductor (cap + jacket) | — | **MISSING** | no peaked cap (CHR 136–139 / 190–193 / 244–247 / 298–301 are horned helmets and crowns). Keep the code-drawn cap |
| Vision cones | the sim's polygons (`VisionConeBuilder`), never Godot lights | OK (code) | option A: additive light on a multiplied dusk; option B: today's translucent overlay (spike) |
| Emote "?" / "!" | Emotes Pack `PNG/Pixel/Style 1/emote_question.png`, `emote_exclamation.png`, `emote_exclamations.png`, `emote_alert.png` | OK | G3: `godot/assets/emotes-pack/emotes.png` = style 1 "?" (its blue recoloured to the Suspicious orange) and "!" side by side |
| Emote: duty bell | — | **MISSING** | G3 keeps R3's code-drawn bell in its countdown ring (a balloon would hide the ring) |
| Emote: "knows" eye | — | **MISSING** | G3 keeps R3's code-drawn eye |
| Other S2 marks: watched ring, edge glow, suspicion arcs, notice pulses, alarm lines, last-known-position markers | — | code (unchanged) | they are drawn shapes by design; the spike draws the real `AwarenessView` / `RoleView` on the new map and they stay readable in both options |
| HUD, summary, verdict, mini-games | Pixel UI pack 9-slices and sheet (as Stop Playing GOD! G4), Kenney Fonts `kenpixel.ttf` | OK | KenPixel (OpenGameArt 2011 version) has **capitals only**: titles and numbers only, the default font for running text (A3). G4: `9-Slice/space.png` (panels, darkened) and `space_inlay.png` (bars, signs) |
| Signs (ORDER, STAFF ONLY, STATION) | — | code | G4: KenPixel on the inlay plate |

## What G1 changed (2026-12-15; `godot/Scripts/SpriteCatalog.cs` is now the source of truth)
- Floors: street **741**, café queue **744**, kitchen **747**, café **170**, station hall **16**, platform **14** (the
  rows above list 703/704/706/709/169/13: corner or edge pieces whose dark corner pixel drew a dot grid).
- Platform edge: a code-drawn yellow line on the slab, not CITY 751 (asphalt).
- Wall tops: code-drawn roofs in the slab colours, façades (186 / 190) on south faces only; kitchen fittings IND 332, 392,
  393, 352 on the kitchen's north wall.
- Counter: IND 413 ends (one mirrored), 325 / 414 between. Cabinet: IND **417** + code padlock; unlocked = door open.
- Train and track: code-drawn (`TrainPainter`), not CITY 9 / 345.

## What G2 changed (2026-12-15)
- People: URB walkers, columns 23 left / 24 down / 25 up / **26 right** (no flip needed), rows 3k idle, 3k+1 / 3k+2 walk.
  The player is walker 0 unrecoloured; Projections get hair and clothes from `godot/Shaders/people.gdshader` (the
  per-walker colour keys are listed there). Uniforms stay code-drawn (`UniformPainter.DrawWorn`), as this inventory said.
- World polish: grey flat roof 9-slice CITY 8/9/10/11/14/45/46/47/48 + vents 51/52; shop front 383/384/385; park
  gravel path 894, flower-bed earth 892 (blooms code-drawn), border trees 438/440.

## The specific questions

**Modern characters for 25+ projections?** Only the RPG Urban Pack has modern people: **6 bodies** (4 women/men with
casual clothes, a worker in a hard hat, a bald man), each with 4 directions and a 2-frame walk. Six bodies for 25
people means every body appears four or more times, so **G2 needs the palette-swap shader** (hair + clothes per
Projection). The Roguelike Characters pack has more combinations, but they are squat, front-facing, medieval people
with no walk cycle — they look out of place in a café and a station (`c-day-1280x720-2x-roguelike-people.png`).

**Apron / cap pieces?** None in any of the packs. The Roguelike Characters' head pieces are helmets, crowns and
wizard hats, its shirts have no apron. Both uniforms stay **code-drawn overlays** (R3's `UniformPainter`), moved up to the
body; the apron reads well on URB sprites.

**Café / kitchen / station / train furniture?** Café and kitchen: complete (IND tables, chairs, counters, stoves, sinks,
fridge, cupboards, toilet, plants). Station: barriers, a snack kiosk, ticket machines (CITY 319–321), benches, glass
doors, lamps — but **no turnstile, clock or train**. Train: composed from slabs and glass (or code-drawn); track rails
are code lines.

**Style fit.** The three Roguelike packs (City, Indoor, Characters) are one 2015 family: flat colours, no outlines,
1 px spacing. The RPG Urban Pack (2019) is a *different* style: dark outlines and a lavender-grey palette. A whole Urban
world was not an option (it has no interiors: no tables, kitchen or restroom), so the spike uses **Urban characters
on a Roguelike world**. Its outlined people stand out from the flat map — which is what the game needs — and look of a
piece with it at 2× and 3× (`a-*`, `b-*`, `d-*`, `e-*`). This is a deliberate exception to "one family" for the
characters only (design-art A2); see `docs/decisions.md`.

## Not used

- OpenGameArt's "Modern City Extension" (another author, not Kenney): looked at, not kept.
- Emotes Pack, Pixel UI pack and Kenney Fonts are the same files Stop Playing GOD! uses (copied from its source
  folder); they enter `godot/assets/` in G3 / G4, when the game draws them.
