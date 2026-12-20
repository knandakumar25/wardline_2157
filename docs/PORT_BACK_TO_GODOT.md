# Port back to Godot: ledger

Source of truth for the move from old-engine back to Godot (started 2026-12-19). The last pure Godot tree is commit
`98648bf6` (2026-11-25). The full old-engine project is kept in commit `d7a613ca` on `main` (the old `old-engine-final` tag was deleted on 2026-12-19). Read a old-engine file with
`git show d7a613ca:<path>`.

Of the 75 commits after `98648bf6`, about 50 only ported the Godot game to old-engine. The Godot game already has that work.
The commits below are the real changes made after the conversion started, and they must be carried over.

## Done
- Rename to Wardline 2157: `config/name`, the menu status line (`WARDLINE NET`), and the translation catalog entry.
  Cutscene voice files and old comments still say Axiom Force and were left alone.
- Media from old-engine copied into `assets/`: Wardline soundtrack, the Rio, Reykjavik, Sydney and Mothership art, new
  character renders and images.
- `addons/godot_ai` updated from 4.4.2 to 4.6.2. The `_mcp_game_helper` autoload was removed because 4.6.2 no longer ships it.

- Local-only saves, no sign-in, no leaderboard (`30821678`): `LocalSaveStore` keeps everything in
  `user://saves/local/saves.json` (atomic write, bad file set aside as `.corrupt`). `AuthManager` now only provides the one local
  player. Removed: HTTP save store, sign-in and account menus, leaderboard, `backend/`, account-link tests. Tests:
  `LocalSaveStoreTests` plus the existing save and settlement tests (16 pass). The file is signed with an HMAC and the previous write is kept as `.bak` (`074bc0c0`, as old-engine ended). old-engine's server-side `ScoreGuard` was deleted in `30821678`, so it is not ported.
- Wardline soundtrack, part 1 (`7d38bfcb`): all 12 missions play `mission-NN`, optional operations play `side-operation`, the
  menu and home screens play `menu` and the open world plays `exploration` (through `Global.play_score`). The 21 cues loop
  (`.import` `loop=true`) except `credits`. `music_gain.json` now lists exactly the 21 cues with `res://` keys.
- Credits screen (`scenes/ui/campaign_credits.tscn`, `CampaignCredits.cs`): the Mission 12 results Continue button opens it,
  it plays the `credits` cue once and returns to the main menu at the end or on Skip. Loads headless; not played by hand.

- Beacon fix (`f66b2446`): not needed. Both faults were old-engine-port bugs (build order of the beacon's hit area, and the HUD
  objective being rewritten each step). The Godot `PalaceObjective` builds the hit area in `_Ready` after `Kind` is set,
  and `BeaconOperationMission` already overrides `ComputeObjective`.
- Side missions (`d7d8f9ab`): six new levels from the beacon template (`scenes/gameplay/*_op.tscn` and `beirut_cedar_depot`,
  `mothership_growth_spire`), four registered in Los Angeles (`WorldContentCatalog.BuiltSideOperationIds`), Beirut's second
  operation through `CitySpec.SecondOperation`, `SideMissionList`, `WorldStorage.LoadAllRecordsAsync` and
  `SelectCityForOperationAsync`, and a "Side missions" button and list on the mission select screen
  (`SideMissionsPanel.cs`). Godot already paid rewards into the owning city's record, so old-engine's reward fix is not needed.
  Differences from old-engine: each level also has four sentries (old-engine had none); start heights follow each level's ground.
  The Mothership level exists but is not registered until its city is ported. Scenes load headless; none has been played, so
  jump gaps and enemy placement are unchecked.

- Open-world expansion (`b1192ec8`): Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership (`scripts/world/cities/*City.cs`,
  copied from old-engine with `res://` paths), their four operation levels (`rio_cable_station`, `reykjavik_steam_works`,
  `sydney_botany_terminal`, `mothership_engine_core`; four sentries each, as for the side missions) and the Mothership's second
  operation. They open when Mission 12 is cleared: `WorldDefinition.UnlockAfterMission`, `CityRegistry.IsOpen(..., missionsCleared)`,
  and travel carries the cleared-mission count into city records. Art (64 images) was already copied. Tests: city, travel,
  unlock, side-mission and `ExpansionArtTests` (168 pass). Not flown to or played by hand.

- Soundtrack part 2: `Global` now has a duck table (`set_score_duck`, `clear_score_duck`, `register_score_player`). Pause lowers
  the score 9 dB, a voiced mission line 7 dB, and the results bed plays 8 dB lower during the scorecard fanfare
  (`play_results_score`). `results` plays on the scorecard, `act-card` on the Act II end and Act III start screens, and
  `cinematic-act-N` under the story intro (Act 1), Act II opening (2) and the Stratos Docks and Spire Outer Hull intros (3).
  Checked by build, the music/scorecard/credits NUnit sets (6) and headless loads only. `addons/gdUnit4/bin/` was missing; restored `GdUnitCmdTool.gd` and `GdUnitCopyLog.gd` from the GdUnit4 v6.2.1 release (matches plugin.cfg). GdUnit4 now runs: speech queue (8), Act II end (2), Act III start (2) and Act II opening (6) pass. Full GdUnit4 run (78 files, 402 tests): 4 failures, all stale tests, now fixed and re-run green on their own files: two sign-in tests (settings-without-account, browser sign-in UI, both for removed behaviour), the menu gate test (rewritten to follow save readiness) and the map list count (323: 16 terminals now). Not listened to.

## To do, in this order
1. Menu and controller focus fixes (`2224db3f`, `4537c44d` menu layout and mission endings). Both were fixes to old-engine-only menu
   code, so first check whether the Godot menus have the same faults.
2. Soundtrack: still unchecked by ear. `deployment_cutscene.gd` and the other intros not listed under Done just stop the menu
   theme; they could take a `cinematic-act-N` bed too.
3. (Dropped by the owner, 2026-12-19) The silent EOS Device ID login is not carried over; the game stays fully offline.

## Not carried over
- All old-engine-only layers: `Ax...2D` physics, `GodotCanvas`, tween ports, TextMeshPro, parity harness, old-engine Editor scripts.
- Windows-only export: set by editing the Godot export presets in Phase 4.
