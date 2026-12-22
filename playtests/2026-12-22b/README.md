# Playtest 4: stuck, and losing without learning why (2026-12-22)

One human run, build `0761f3d` (P2). `data/` is the game data it was played with, so it keeps replaying exactly.

| Run | Length | Hostile episodes | Collapses | Thrown out of layer 2 | Reached layer 3 |
| --- | --- | --- | --- | --- | --- |
| `run-2026-12-22_02-05-20.json` | 856 s | 9 | 7 | 3 times | no |

## What happened
- **Stuck on the train in layer 1 (280–452 s).** Nothing counts while the dream is hostile, so running through the street
  with the briefcase did not. The dream calmed down behind the station kiosk; the step still wanted the street, already
  behind the player. They got out by chance, changed clothes, and blamed the uniform.
- **Layer 2's conductor uniform hung beyond the gate**, in the platform crowd: five to six people saw the change.
- **The ticket was never found** (E next to the inspector): the player jumped the barrier every time.
- **Seven losses gave five first hints, one second one and never a plain one**; a cut queue (577.7 s) and a barrier jump in a waiter's
  uniform (776.4 s) gave none.
- **Repeats:** one queue cut counted three times within 0.5 s; the waiter's uniform counted at every zone border; H pressed
  twice hid and left again; H was pressed 16 times too far from a hiding place while nobody was hunting.

Fixed in P2.1 (`docs/progress.md`).
