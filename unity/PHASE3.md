# Mob Rush — Unity Phase 3 (2.5s castle smash + enemy clashes)

Builds on Phases 1–2. New files: `Scripts/Finale/CastleFinaleController.cs`,
`Scripts/Combat/EnemySquadController.cs`. Small hooks added to
`MobCrowdManager` (`TakeFrontUnit`, `ReturnUnitToPool`, `FrontZ`,
`SetSpeedScale`, `CheerFor`) and `GameFlow` (`BeginFinale`/`FinaleActive`
defeat guard) — no Phase 1/2 behaviour changes outside the finale/clash.

## Castle smash (time-budgeted, ~2.2s)

- Trigger: crowd centroid crosses `Trigger Z` (set ≈ gate world Z − 7, and
  the same value as GameFlow's `Castle Threshold Z`). Camera rig moves to
  `Finale Camera Offset` over 0.6s; crowd stops.
- Launch rate = `Clamp(CastleHP / TimeBudget, 10, 45)` per second; HP > 60
  switches to synchronized bursts of 5. Front units leap the gate distance
  (accelerating arc), impact, and return to the pool.
- Per-hit juice: door material flashes white, door punch-scale
  `(0.08, −0.06, 0.08)`, impact sparks at the hit point, 0.08-amplitude
  camera shake, impact pitch rising 0.9 → 1.5 as HP falls.
- Climax at HP 0: intact door hides, 10–15 debris chunks burst outward
  (gravity, spin, auto-hide after 2s), gold burst, survivors cheer-hop,
  bass smash + delayed chime, then after 0.8s `NotifyCastleDestroyed()`
  shows Victory at exactly 100%.
- Defeat edge: units exhausted with HP remaining (and nothing in flight)
  routes to `NotifyDefeat()` — with the finale guard preventing a false
  defeat when the last launched unit kills the gate.

## Enemy squads (<1.5s clashes)

- Trigger: crowd **FrontZ** overlaps the squad front band with horizontal
  overlap. Steering wide around a squad dodges it entirely.
- During the clash the crowd slows (`SetSpeedScale 0.25`), enemies pull
  toward the front line, and pairs are popped front-to-front every
  `tickInterval` with blue/red puffs and rising-pitch pops. Pair rate is
  sized from `targetClashDuration` (1.5s), so any squad size resolves in
  budget. Enemy count is set per-squad (`SetCount`) for Phase 4 levels.

## Inspector wiring (new in Phase 3)

1. **CastleFinaleController** (place at the castle): assign Crowd, Flow,
   Gate Point (empty at door centre), Gate Renderer (intact door — use the
   Blender kit's `SM_Castle_GateIntact` or your gate mesh), Impact Burst +
   Gold Burst ParticleSystems, optional Camera Rig (the camera's parent)
   + offset, SFX source/clips, `Castle HP`, `Trigger Z`, and 10–15 debris
   chunk Transforms parked inactive at the door. *Camera shake applies to
   `Camera.main` local position — if your rig writes camera position every
   frame, parent the camera under the rig and shake the camera itself.*
2. **EnemySquadController** (one per squad, unrotated root at the squad
   front line): assign Crowd, an enemy MobUnit prefab (red palette variant
   of the player prefab — the squad never applies the player skin), puffs
   and pop SFX. Set `Enemy Count` for this encounter.

## 3-point Play Mode verification (Phase gate)

1. **Smash duration** — Arrive with ~30 units, then repeat with
   *Debug: Set 150 units*: in both runs the gate falls within ~3s of arrival
   (set `Castle HP 80` once to also see burst-of-5 launching).
2. **Clash speed + dodge** — Hit a squad head-on: fight resolves in < 1.5s
   with paired pops and the crowd visibly slowing then resuming; steer wide
   around a second squad and confirm no fight triggers.
3. **Climax feel** — Final hit: door vanishes into debris + gold burst,
   survivors cheer-hop, chime plays, and Victory shows at exactly 100%.
   Then arrive under-powered once (Set 5 units vs 27 HP) and confirm defeat
   fires instead of a soft-lock.

Phase 4 next (obstacles, moving gates, cannon decision, `LevelConfig` +
5 balanced levels), pending your verification above.
