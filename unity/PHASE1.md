# Mob Rush — Unity Phase 1 (Bug fixes, gate math, instant start)

> **Audit result:** no existing Mob Rush Unity scripts were found in the
> workspace (the only Unity project present is the unrelated `unity-dr-driving`
> car game). This is therefore a greenfield drop-in package, structured so the
> later phases slot in without rewiring:
>
> | System | Phase 1 file | Later phases plug in at |
> |---|---|---|
> | Run state / instant start / progress | `Scripts/Core/GameFlow.cs`, `GameState.cs` | Phase 3 calls `NotifyCastleDestroyed()` |
> | Crowd pool + movement + gate evaluation | `Scripts/Crowd/MobCrowdManager.cs`, `MobUnit.cs` | Phase 2 replaces `SlotLocal()` (spiral + width cap) |
> | Paired gates / ground pads | `Scripts/Gates/GatePairController.cs`, `GroundPadController.cs`, `Core/GateOperation.cs` | Phase 4 moving gates reuse `Resolve()` |
> | Progress bar / popups | `Scripts/UI/RunProgressUI.cs`, `FloatingPopup*.cs` | Phase 6 restyles |

## Prerequisites (one-time, in YOUR Unity project)

1. Unity **2022.3 LTS+** with **URP** and an Android build target.
2. **TextMeshPro**: Window → TextMeshPro → Import TMP Essential Resources.
3. **DOTween (Free)** from the Asset Store, then
   Tools → Demigiant → DOTween Utility Panel → **Setup DOTween**.
4. Copy `unity/Assets/MobRush/` into your project's `Assets/`.
   Scripts compile against DOTween + TMP only — no other packages needed.

## Scene wiring (exact)

1. **CrowdRoot** — empty GameObject at the spawn point (front-center of the
   mob). Add `MobCrowdManager`. Assign: `Crowd Root` = itself,
   `Unit Prefab` = MobUnit prefab (below), `Flow` = GameFlow (step 4).
   Leave `Initial Count` 10 for Phase 1 testing (Phase 4 balances it).
2. **MobUnit prefab** — a capsule/character mesh child (use the Blender kit's
   `SM_MobUnit.fbx`, Prompt 2). **No Rigidbody, no Collider — ever.**
3. **GatePair prefab** — root rotated **Y 180°** so the panes/labels face the
   incoming crowd and chase camera. Children: `FrameLeft`/`FrameRight`
   (Transform) each containing a glass plane (Renderer) and a **TextMeshPro**
   (3D) label. Add `GatePairController`; per panel set Operation/Value and
   assign Frame/Glass/Label. Assign `Crowd` (the manager), `Popup Spawner`,
   an AudioSource + clips. Labels and pane colours are set automatically.
4. **GameFlow** — empty GameObject with `GameFlow` + `RunProgressUI` targets:
   assign `Crowd`, `Progress UI`, `Slide Hint` (a bottom-center RectTransform
   with "SLIDE TO PLAY" TMP text), `Level Start Z` (CrowdRoot z at spawn),
   `Castle Threshold Z` (z where the castle fight starts).
5. **PopupSpawner** — empty GameObject with `FloatingPopupSpawner`; assign a
   world-space **TextMeshPro** prefab with `FloatingPopup` on it. Assign this
   spawner to every gate and pad.
6. **GroundPad** — flat circle/plane mesh on the track + child TextMeshPro,
   `GroundPadController` on the root; assign Crowd, Popup Spawner, Pad Text,
   Pad Renderer. (If pad text ever reads inverted through your camera, flip
   the pad root Y by 180° — the −90°/180° Euler variant the checklist catches.)
7. **Camera** — main camera behind the mob looking forward (+Z). Gate FOV
   punch reads `Camera.main` automatically.

## 3-point Play Mode verification (Phase gate)

1. **Instant start** — Press Play: the level loads frozen in
   `WaitingForInput` with the camera already on the mob and the
   "SLIDE TO PLAY" hint sliding; **no 3-2-1-GO anywhere**. First touch/click
   (even a tap) → run starts that same frame and the hint shrinks away.
2. **Gate math** — Steer fully into the **+20** side of a +20/−15 pair:
   only `+20` fires (popup + count increases by exactly 20, pane shatters);
   the −15 never fires even with a wide mob. Then straddle a pair dead-center
   (centroid within 0.25 of the divider): the beneficial gate is awarded.
   Repeat through an x2 gate: FOV pulses +3° for ~0.18s.
3. **Pads + progress** — Drive over a +5 pad: white flash, `+5` popup, count
   +5, and it cannot re-fire while you linger. Watch the progress bar track
   `centroid.z` 0→100%; right-click `GameFlow` → *Debug: Force Victory* and
   confirm it snaps to exactly **100%** (the stuck-at-99% bug).

**Known Phase 1 limits (by design — later phases):** simple grid formation
(Phase 2: spiral + width cap + unified palette), no castle-smash finale yet
(`NotifyCastleDestroyed` hook ready, Phase 3), no ScriptableObject levels
(Phase 4), home-screen UI is your existing canvas (Phase 6).

*Note: scripts were authored in this repo without a Unity Editor present, so
the first compile happens in your project — the checklist above is the gate.
Do not proceed to Phase 2 until all three points pass.*
