# Playtest 3: speedrunning wins (2026-12-22)

Two human runs through all three layers, recorded before milestone P1. `data/` is the game data they were played with
(data version `e4c154bdb003`), so both keep replaying exactly.

| Run | Won in | Layers 1 / 2 / 3 | Hostile episodes | Collapses | Hits taken |
| --- | --- | --- | --- | --- | --- |
| `natural.json` | 264.8 s | 77.9 / 98.2 / 88.6 s | 2 | 0 | 0 |
| `uniforms.json` | 382.0 s | 131.7 / 213.5 / 36.7 s | 4 | 1 | 4 |

## Where pressure was missing
- **Layer 1 was never hostile**, in either run.
- **Being chased cost nothing.** Six hostile episodes, and only one had any hits (the four that led to the collapse).
- **The mission went on during the chase:** `find_briefcase` and `leave_quietly` finished while hostile in both of
  natural's episodes, `leave_quietly` in one of uniforms' layer 2 episodes.
- **Ignoring the chase was the fastest way to play.** Uniforms' layer 3: hostile at 374.9 s, then `leave_quietly`,
  `catch_train` and `hand_over` within 7.1 s, no hiding, no hit. Natural hid and calmed the dream there and needed 88.6 s.
- **A collapse cost seconds:** uniforms finished layer 2 14.7 s after theirs.

Cause: running (6.0 tiles/s, no limit) against a chase of 4.4. The longest single sprint was 4.9 s.
