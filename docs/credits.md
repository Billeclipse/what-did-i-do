# Credits — third-party art, key art and music

Every pack in this table is **CC0 1.0** (public domain dedication): no attribution is required, but it is given here gladly.
Only the files the project draws are in the repo, under `godot/assets/<pack>/`, each folder with the pack's own licence
file (design-art A6). Nothing paid; the only files that are not CC0 are the key art and the music below. Total under
`godot/assets/` at R6: 7.4 MB (budget 10 MB).

| Pack | Author | Version / date | Where it was downloaded | Licence | In the repo |
| --- | --- | --- | --- | --- | --- |
| Roguelike Modern City pack | Kenney (kenney.nl) | 2015 (no version number) | https://opengameart.org/content/roguelike-modern-city-pack (`Roguelike Modern City pack.zip`) | CC0 | `godot/assets/roguelike-city/` — `roguelikeCity_magenta.png` (the sheet with transparency; the zip swaps the two names), `License.txt` |
| Roguelike Indoor pack | Kenney | 2015 (no version number) | https://opengameart.org/content/roguelike-indoor-pack (`Roguelike Indoor pack.zip`) | CC0 | `godot/assets/roguelike-indoor/` — `roguelikeIndoor_transparent.png`, `License.txt` |
| Roguelike Characters pack | Kenney | 2015 (no version number) | https://opengameart.org/content/roguelike-character-pack (`Roguelike Characters pack.zip`) | CC0 | `godot/assets/roguelike-characters/` — `roguelikeChar_transparent.png`, `License.txt` (G0 comparison only) |
| RPG Urban Pack | Kenney | 1.0, 2019-01-05 | https://opengameart.org/content/rpg-urban-pack (`kenney_RPGurbanPack.zip`) | CC0 | `godot/assets/rpg-urban-pack/` — `tilemap_packed.png`, `License.txt` |
| Pixel UI pack | Kenney | no version number | https://opengameart.org/content/pixel-ui-pack-750-assets | CC0 | `godot/assets/pixel-ui-pack/` — `space.png`, `space_inlay.png` (from `9-Slice/`), `License.txt` |
| Kenney Fonts | Kenney | no version number | https://opengameart.org/content/kenney-fonts | CC0 | `godot/assets/kenney-fonts/` — `kenpixel.ttf`, `License.txt` (the pack's `license.txt`) |
| Emotes Pack | Kenney | no version number | https://opengameart.org/content/emotes-pack | CC0 | `godot/assets/emotes-pack/` — `emotes.png` (made in G3 from `PNG/Pixel/Style 1/emote_question.png`, its blue recoloured orange, and `emote_exclamation.png`), `License.txt` |

Pixel UI pack, Kenney Fonts and the Emotes Pack are the same zips Stop Playing GOD! took from OpenGameArt.

The packs were fetched from Kenney's own OpenGameArt uploads (scripted downloads from kenney.nl were refused for Stop
Playing GOD!, so OpenGameArt was used directly); the licence files inside the zips are the ones copied. The unzipped
packs live outside the repo in a folder of the owner. Which sprite each game thing uses: `docs/art-inventory.md`.

The game itself runs on the **Godot Engine** (MIT) and **.NET** (MIT); their notices and those of their parts are in the
`LICENSES` folder of the released zip (`scripts/build-release.ps1`).

## Key art — not CC0, not under the MIT licence
| File | What | Made by |
| --- | --- | --- |
| `godot/assets/key-art/title-background.jpg` | the painting behind the title screen | the project owner, **AI-generated** with the tools in Picsart, December 2026 |
| `godot/assets/key-art/title-logo.png` | the "What Did I Do?" lettering | the same |
| `godot/assets/key-art/wdid-icon.png`, `wdid-icon.ico` | the icon of the window, the exe and the taskbar | the same: cut from the title logo |

These files are the first exception to the CC0-only rule (`docs/decisions.md`, R5a; the icon: R6). They are **not** covered by the
repository's MIT licence and not offered under CC0: do not reuse them outside this game without asking the owner.

## Music — not CC0, not under the MIT licence
**Made with ElevenMusic** (AI-generated) by the project owner, December 2026. The credit is also shown in the game's options
and in the README.

| File | Song | ElevenMusic id | Heard |
| --- | --- | --- | --- |
| `godot/assets/music/music-cafe.ogg` | Boulevard Mirage | 6b29e8461f9a2f8222a5d418 | title, layer 1, final screen |
| `godot/assets/music/music-night.ogg` | Blue Hollow, take 2 | 6b29e9b23ea65f1050a5eebd | layer 2 |
| `godot/assets/music/music-deep.ogg` | Deep Below, take 2 | 6b29e9b6da06d1eeb6ebd985 | layer 3 |
| `godot/assets/music/music-chase.ogg` | Stolen Seconds, take 2 | 6b29e9b71075dad49c3e2f04 | while the dream is hostile |

These four files are the second exception (`docs/decisions.md`, M1). They are **not** covered by the repository's MIT licence
and not offered under CC0: do not reuse them outside this game. ElevenMusic's terms (11 September 2026) ask for a reasonably
prominent "Made with ElevenMusic" wherever the game is shown, and songs of the free plan may not go to streaming services.
