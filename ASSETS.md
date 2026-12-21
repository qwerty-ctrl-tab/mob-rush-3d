# Assets & credits

All third-party assets in this repo are copied from the owner's private
design-resources archive: https://github.com/qwerty-ctrl-tab/design-resources-private
(kept there as a personal reference collection; licenses belong to the
respective owners). Only the files below are used by the game.

| File | Used for | Source in archive |
|---|---|---|
| `assets/fonts/Grifter-Bold.woff2` | Display font: logo, buttons, HUD numbers, in-game gate/counter labels | `sites/PART 06 - App Development/scrnshts-club/assets/fonts/` (scrn.shots) |
| `assets/fonts/Inter-Variable.woff2` | UI/body text | `sites/PART 04 - Motion/affectui-com/assets/assets/` (Inter, SIL Open Font License) |
| `assets/illustrations/avatar-bro-full.svg` | Menu mascot + level-complete art | `sites/PART 03 - Icons & Illustrations/storyset-com/assets/images/avatar-bro.svg` (Storyset) |
| `assets/illustrations/avatar-amico-full.svg` | Level-failed art + favicon | `sites/PART 03 - Icons & Illustrations/storyset-com/assets/images/avatar-amico.svg` (Storyset) |

Notes:
- The two Storyset SVGs ship with a 500×500 viewBox that crops their artwork;
  in this repo their viewBox is widened to frame the full character
  (artwork unchanged). Storyset free illustrations require attribution —
  credit: Storyset / Freepik.
- Everything else (3D characters, track, castle, sounds) is generated
  procedurally in code (`index.html`) — no other files are needed to run.
