# Mob Rush — Unity Phase 2 (Liquid crowd, pooling, unified skin)

Builds on Phase 1 (`PHASE1.md`). Changes are confined to the crowd system;
gate/pad/flow code from Phase 1 is untouched and keeps working.

## What changed

| File | Change |
|---|---|
| `Scripts/Crowd/MobCrowdManager.cs` | `SlotLocal()` is now a **golden-angle spiral** (`angle = i * 2.3999632`, `r = spacing * sqrt(i)`) instead of the rigid grid. X-overflow past `maxCrowdHalfWidth` (1.8) is pushed **backward (-Z)** into a teardrop tail. Units follow slots with frame-rate-independent exponential damping + per-unit noise/jostle, bank into lateral velocity (yaw ±18°, roll ±12°), and every unit's X is hard-clamped to the road. Added `SetSkin()` + Debug context menus (Set 150 / Set 5 units). |
| `Scripts/Crowd/MobUnit.cs` | Per-unit `NoiseOffset`/`JostlePhase` randomised on spawn; `ApplySkin(team, accent)` swaps material slots by name (`*Accent*` → accent, else team) using shared materials. |
| `Scripts/Core/MobSkinConfig.cs` *(new)* | ScriptableObject palette: `teamColor`/`accentColor` + optional material overrides. Auto-built materials get `enableInstancing = true`. |

Pooling was already in place from Phase 1 (`ObjectPool<MobUnit>`, pre-warm 250,
max 400) and spawn punch-scale (0.2 → 1.15 → 1.0, 0.18s) fires on every count increase.

## Inspector wiring (new in Phase 2)

1. **Create a skin**: right-click in Project → Create → Mob Rush →
   Mob Skin Config. Set colours (default Royal Blue `#2563EB` / accent
   `#232936`), **or** assign your own materials to `Team Material` /
   `Accent Material` and tick **Enable GPU Instancing** on each.
2. **MobCrowdManager**: assign it to `Active Skin`. `Max Crowd Half Width`
   defaults to 1.8 (road is 7 wide → `Road Half Width` 3.5). Tune
   `Unit Spacing` (0.38 default) for crowd density.
3. **MobUnit prefab**: meshes must carry material slots named
   `M_TeamColor` / `M_Accent` (the Blender kit, Prompt 2, already does).
   No other setup — slots are captured automatically on first spawn.
   Runtime-swapping skins later = call `crowd.SetSkin(config)` (shop).

## 3-point Play Mode verification (Phase gate)

1. **Width cap at scale** — In Play, right-click `MobCrowdManager` →
   *Debug: Set 150 units*. The crowd must stay inside the road (never wider
   than ~±1.8 around the centroid, never touching both lanes at once) and
   stream backward into an oval/teardrop instead of a wide slab.
2. **Gate choice still works wide** — With 150 units active, steer into one
   side of a gate pair: exactly one gate fires (centroid test from Phase 1),
   spawn punch is visible, and units keep packing organically (no grid rows).
3. **Fluid motion + unified palette** — Sweep hard left/right: units bank
   (roll/yaw) into the drag and jostle individually instead of sliding as one
   block; every unit wears the identical team/accent colours (swap the
   `Active Skin` asset mid-play → whole crowd recolours instantly).

**Notes:** slot `i` never moves when the count changes, so gates never
reshuffle the crowd. Forward units can sit a few metres ahead of the root at
very large counts — gates still resolve on the centroid Z-crossing as in
Phase 1; Phase 3's enemy clash uses a front-of-crowd check. Phase 3 next
(castle smash < 3s + enemy clashes), pending your verification above.
