# Draw order: the original layers to old-engine sorting

Draw order and collision layers. Layer numbers are the CanvasLayer and z values used by the code.

## How the original orders drawing (what old-engine must reproduce)

1. **CanvasLayers** are drawn in ascending `layer` order. The world itself is layer 0. A layer with the same number as another draws in tree order.
2. **Within one layer**, CanvasItems draw in tree order (depth first, parent before children), unless `z_index` changes it. `z_index` is relative to the parent by default (`z_as_relative = true`).
3. **`YSortEnabled`** (used in the open world) sorts children by their Y position, with lower Y drawn first.

## CanvasLayers in use

| Layer | Owner | Where set |
|---|---|---|
| -10 | `BackdropLayer` (parallax skyline behind every mission) | `CodeLevel.cs:419`, `LaterCodeLevel.cs:39` |
| 0 | World (levels, actors, props) | default |
| 1 | `CyberCombatHud` (combat HUD) | `cyber_combat_hud.scene` (no `layer` line, so default 1) |
| 5 | `MissionHUD` (objective, squad strip, prompts) | `CodeLevel.cs:777`, `IsometricMission.cs:278` |
| 20 | `TouchControls` (mobile on-screen controls) | `TouchControls.cs:54`, `:64` |
| 30 | `WorldHUD` (open world) | `NeoKyotoWorld.cs:841` |
| 30 | Act II opening, Cyber-Grave intro, Foundry Forge intro | `act_ii_opening.scene`, `cyber_grave_intro.scene`, `foundry_forge_intro.scene` |
| 35 | `ActIIEndScreen` | `act_ii_end_screen.scene` |
| 36 | `ActIIIStartScreen` | `act_iii_start_screen.scene` |
| 40 | All other mission intros and aftermaths, `TokyoRemembers`, `OperationResults` | `CodeLevel.cs:291–742`, `NeonRustMission.cs:273`, `ShatteredAegisMission.cs:208`, `JudgmentDayIntro.cs:80`, `CityOperationMission.cs:35`, and the remaining cutscene `.scene` files |
| 50 | `CyberVictoryScorecard` | `cyber_victory_scorecard.scene` |
| 90 | Control-scheme prompt banner (Keyboard or Gamepad) | `Global:96` |
| 100 | Gamepad connect/disconnect toast (`show_gamepad_toast`) | `Global:234` |
| 150 | `CyberDropdown` popup list | `CyberDropdown.cs:158` |

Classes that are CanvasLayers themselves: ActIIEndScreen, ActIIIStartScreen, ActIIOpening, all `*Intro`/`*Aftermath` classes, TokyoRemembers, CyberCombatHud, CyberVictoryScorecard, TouchControls and WildfireAftermath.

## z_index values in use

- **Code** (25 assignments):
  - -100: `IsometricMission.cs:85` (ground)
  - -10: `WorldChunkView.cs:25` (open-world ground chunk)
  - -5: NeonRust background art
  - -3, -2, -1: Neon Rust and Shattered Aegis scenery, and the open-world player shadow and parts (`ExplorationPlayer.cs:70`, `:98`)
  - 1, 2, 3: CampaignArtwork boss parts (`CampaignArtwork.cs:163`) and `WorldEncounters` (`NeoKyotoWorld.cs:219`)
  - 10: open-world props, which are also Y-sorted (`WorldChunkView.cs:26`)
  - 20: mission particles (`CodeLevel.cs:532`, `ConcreteWildfireMission.cs:347`, `NeonRustMission.cs:394`)
  - 200: dropdown list (`CyberDropdown.cs:164`)
- **Scenes** (7): `main_menu.scene` uses 10, 100 and 101 (twice); `game_home.scene` uses 10; `deployment_cutscene.scene` uses 10 and 20.

## old-engine mapping (CanvasLayers built in Phase 5b slice 13; z_index and Y-sort still to build)

- **CanvasLayers (built: `AxCanvasLayer`).** Each CanvasLayer is a GameObject with a `SortingGroup` whose `sortingOrder` is the original layer. `sortAtRoot` is on, so a layer nested in another still sorts on its own number.
  - Sorting layers, in draw order: `Backdrop` (negative the original layers, such as the -10 skyline), `Default` and `World` (the original world, layer 0), then `Screen` (the original layers 0 and above). So -10 always draws before the world, and every UI layer draws after it whatever the world's own sorting orders are.
  - Screen space: before each camera renders, a layer moves to the camera's top-left corner. It scales so one layer pixel is one pixel of the original viewport (1920 x 1080, widened or heightened by the `expand` aspect). The camera's position and zoom do not reach it, and neither do its parents' transforms. These are not uGUI Canvases, because all game drawing goes through `AxCanvasItem` meshes.
  - Items in a layer other than 0 are unlit, because the original lights reach only layer 0. Modulate and texture-filter inheritance stop at the layer. `Visible = false` hides the layer without deactivating its children.
  - old-engine assigns renderers to sorting groups once per frame, so the layer refreshes the groups (`SortingGroup.UpdateAllSortingGroups`) before each render. Without that, a layer built in the same frame draws outside its group.
- **Inside a layer:** `SpriteRenderer.sortingOrder` (and `Canvas.sortingOrder` for nested UI) = absolute z_index × 64 + tree-order index within that z bucket.
  - The absolute z_index adds up the parents' z_index when `z_as_relative`.
  - The ×64 spacing keeps tree order inside one z value; no bucket here holds more than 64 siblings at the same z.
  - The largest value, 200 × 64 = 12,800, fits old-engine's 16-bit range (±32,767).
- **Y-sort:** the open-world props parent uses a `SortingGroup` with the URP 2D renderer's transparency sort axis set to (0, 1, 0). Lower Y draws first, as in the original.
- **Verification:** the Phase 5 test scenes record a screenshot of overlapping sprites at each z value against the original goldens.

## Physics collision layers (for old-engine physics layers)

| the original bit | Used by | old-engine layer (Phase 5) |
|---|---|---|
| 1 | Level geometry: `PalacePlatform`, `PalaceMovingPlatform`, `AbilityGate` solid, `MissionInterlock2D`, open-world static bodies | `Phys1_World` |
| 2 | Damageable enemies and objectives: sentries, gunner, the six later bosses, Aegis device, palace objective; the open-world player | `Phys2_Hurtbox` |
| 4 | Isometric beacon hit area, isometric purge drone | `Phys3_Iso` (the original value 4 = bit 3) |
| 6 | Vanguard-X boss (`ShatteredAegisMission.cs:265`, value 6 = bits 2 and 3) | `Phys2_Hurtbox` and `Phys3_Iso` |
| 0 | Projectiles and hazard areas that only detect (missiles, plasma bolts, slag ball, coolant vent, laser grid) | no layer; detection through masks only |

`CollisionMask` values are copied as old-engine layer-collision settings in the same Phase 5 table. The original layer numbers here are bit values, as written in code (`CollisionLayer = 6` means bits 2 and 3).
