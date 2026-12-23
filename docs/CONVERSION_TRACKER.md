# C# to GDScript conversion tracker

Method, agreed 2026-12-20: write each new `.gd` beside its `.cs` (snake_case file, same `class_name`) and leave scenes, autoloads and the C# alone until the final switch, so the game keeps working. A GDScript class and a C# class of the same name coexist. At the switch: point scenes and autoloads at the `.gd` files, update GDScript callers to snake_case method names, delete every `.cs` except `scripts/eos/`, delete `GdGain.cs` and `LevelCatalogBridge.cs`, and port the NUnit tests to GdUnit4.

Rules learned:
- **Autoload scripts get no `class_name`** (`LocaleService`, `InputPromptService`, `SessionManager`, `AuthManager`, `UISoundManager`, `CharacterProgressionManager`): a global class named like an autoload hides the autoload and breaks every script that uses it. Found 2026-12-20.
- Saves keep the C# file layout (PascalCase keys, HMAC over the `data` text) so existing saves load.
- Stores are synchronous in GDScript; callers may still `await` them.
- Mission `music_path` stays a literal string (`docs/agents/godot.md`); `tools/assets/music_gain.py` and the music gain test must read the GDScript form at the switch.
- `WildfireText` texts are a format string with `{0}` placeholders plus an args array (GDScript has no interpolated-string type); `{{`/`}}` are literal braces; `{0:N0}`-style specifiers are not supported, so format numbers first. Methods: `get_text`, `set_text`, `bind`, `interpolate`, `format_named` (was `Format`, fields `{name}`), `display_value`, `key_value`, `template_value`, `binding`, `refresh_bindings`.
- `WildfireText.binding` calls `InputPromptService.binding(action, pad)`; that autoload is still C# until the switch, so the call only works after `InputPromptService` is converted.
- Dead C# (no scene, script or doc uses it; skipped, owner to decide): `FallingTurtle`, `MissionSummaryUI`, `GameOverUI`, `NeonPulseManager`, `CombatSoundManager`.
- Input prompt names (GDScript callers change at the switch): `InputPromptService.SetPromptContext`->`set_prompt_context`, `Context`->`context`, `ContextActions`->`context_actions`, `PromptsChanged`->`prompts_changed`, `IsGamepad`->`is_gamepad`, `GetBinding`->`get_binding`, `GetContextText`->`get_context_text`, `GetRichContextText`->`get_rich_context_text`, `SetActionButton`->`set_action_button`, `ObserveInput`->`observe_input`. Enums are in `PromptTypes`; static text helpers (`detect_family`, `button_label`) are in `InputPromptLabels`, not on the autoload. `ControllerGlyphCatalog.forced_set`/`platform_set` return `GlyphSet.NONE` instead of null. `InputGlyphText.Set` is `set_label`, `Plain` is `plain`.
- C# `event`s become GDScript `signal`s; `Task` methods become plain functions.
- Check scripts with the compile check (`check_scripts_compile.gd`, scoped to `res://scripts`) after `--import`.

Status values: `written` = the twin exists (compiled at least once, not yet switched); blank = not started. The three gain tables were converted first and their `.cs` deleted.

218 of 248 C# files have a written GDScript twin.

| C# file | Lines | GDScript twin | Status |
|---|---|---|---|
| `scripts/actors/AeroCenturionBoss2D.cs` | 219 | `scripts/actors/aero_centurion_boss2_d.gd` |  |
| `scripts/actors/AeroMissile2D.cs` | 141 | `scripts/actors/aero_missile2_d.gd` |  |
| `scripts/actors/BaseCharacter.cs` | 184 | `scripts/actors/base_character.gd` | written |
| `scripts/actors/BastionPraetorBoss2D.cs` | 242 | `scripts/actors/bastion_praetor_boss2_d.gd` |  |
| `scripts/actors/CyberBossMech2D.cs` | 337 | `scripts/actors/cyber_boss_mech2_d.gd` |  |
| `scripts/actors/CyberDrone2D.cs` | 189 | `scripts/actors/cyber_drone2_d.gd` |  |
| `scripts/actors/CyberShogun.cs` | 895 | `scripts/actors/cyber_shogun.gd` | written |
| `scripts/actors/FallingCharacter.cs` | 64 | `scripts/actors/falling_character.gd` | written |
| `scripts/actors/FallingTurtle.cs` | 22 | `scripts/actors/falling_turtle.gd` | written |
| `scripts/actors/FoundrySlagBall2D.cs` | 119 | `scripts/actors/foundry_slag_ball2_d.gd` |  |
| `scripts/actors/ICampaignProjectile.cs` | 8 | `scripts/actors/i_campaign_projectile.gd` |  |
| `scripts/actors/IgnisColossusBoss2D.cs` | 208 | `scripts/actors/ignis_colossus_boss2_d.gd` |  |
| `scripts/actors/IsometricOperative.cs` | 222 | `scripts/actors/isometric_operative.gd` | written |
| `scripts/actors/IsometricPurgeDrone.cs` | 98 | `scripts/actors/isometric_purge_drone.gd` | written |
| `scripts/actors/MainCharacter.cs` | 185 | `scripts/actors/main_character.gd` | written |
| `scripts/actors/NexusOverseerBoss2D.cs` | 233 | `scripts/actors/nexus_overseer_boss2_d.gd` |  |
| `scripts/actors/NexusPulseBolt2D.cs` | 155 | `scripts/actors/nexus_pulse_bolt2_d.gd` |  |
| `scripts/actors/OperativeProfile.cs` | 210 | `scripts/actors/operative_profile.gd` | written |
| `scripts/actors/OperativeVisuals.cs` | 77 | `scripts/actors/operative_visuals.gd` | written |
| `scripts/actors/PalaceOperative.cs` | 26 | `scripts/actors/palace_operative.gd` | written |
| `scripts/actors/PalaceSentry.cs` | 122 | `scripts/actors/palace_sentry.gd` | written |
| `scripts/actors/PraetorPlasmaBolt2D.cs` | 156 | `scripts/actors/praetor_plasma_bolt2_d.gd` |  |
| `scripts/actors/SpirePlasmaBolt2D.cs` | 142 | `scripts/actors/spire_plasma_bolt2_d.gd` |  |
| `scripts/actors/SpireSentinelBoss2D.cs` | 216 | `scripts/actors/spire_sentinel_boss2_d.gd` |  |
| `scripts/actors/VoidCommanderBoss2D.cs` | 263 | `scripts/actors/void_commander_boss2_d.gd` |  |
| `scripts/actors/VoidPlasmaSlash2D.cs` | 162 | `scripts/actors/void_plasma_slash2_d.gd` |  |
| `scripts/gameplay/AbilityGate.cs` | 185 | `scripts/gameplay/ability_gate.gd` | written |
| `scripts/gameplay/AegisBossController.cs` | 151 | `scripts/gameplay/aegis_boss_controller.gd` | written |
| `scripts/gameplay/AegisCivilian.cs` | 8 | `scripts/gameplay/aegis_civilian.gd` | written |
| `scripts/gameplay/AegisDevice.cs` | 45 | `scripts/gameplay/aegis_device.gd` | written |
| `scripts/gameplay/AegisDialogue.cs` | 21 | `scripts/gameplay/aegis_dialogue.gd` | written |
| `scripts/gameplay/AegisProgress.cs` | 48 | `scripts/gameplay/aegis_progress.gd` | written |
| `scripts/gameplay/AegisVent.cs` | 42 | `scripts/gameplay/aegis_vent.gd` | written |
| `scripts/gameplay/AegisVisual.cs` | 15 | `scripts/gameplay/aegis_visual.gd` | written |
| `scripts/gameplay/ApexBastionMission.cs` | 506 | `scripts/gameplay/apex_bastion_mission.gd` | written |
| `scripts/gameplay/ApexBastionProgress.cs` | 130 | `scripts/gameplay/apex_bastion_progress.gd` | written |
| `scripts/gameplay/BeaconOperationMission.cs` | 79 | `scripts/gameplay/beacon_operation_mission.gd` | written |
| `scripts/gameplay/BeirutBroadcastTowerMission.cs` | 61 | `scripts/gameplay/beirut_broadcast_tower_mission.gd` | written |
| `scripts/gameplay/BeirutCedarDepotMission.cs` | 50 | `scripts/gameplay/beirut_cedar_depot_mission.gd` | written |
| `scripts/gameplay/CityOperationMission.cs` | 82 | `scripts/gameplay/city_operation_mission.gd` | written |
| `scripts/gameplay/CodeLevel.cs` | 1044 | `scripts/gameplay/code_level.gd` | written |
| `scripts/gameplay/ConcreteWildfireMission.cs` | 352 | `scripts/gameplay/concrete_wildfire_mission.gd` | written |
| `scripts/gameplay/CoolantVent.cs` | 130 | `scripts/gameplay/coolant_vent.gd` | written |
| `scripts/gameplay/CyberBossMissile2D.cs` | 91 | `scripts/gameplay/cyber_boss_missile2_d.gd` |  |
| `scripts/gameplay/CyberGraveMission.cs` | 490 | `scripts/gameplay/cyber_grave_mission.gd` | written |
| `scripts/gameplay/CyberGraveProgress.cs` | 111 | `scripts/gameplay/cyber_grave_progress.gd` | written |
| `scripts/gameplay/CyberHazardFloor2D.cs` | 126 | `scripts/gameplay/cyber_hazard_floor2_d.gd` |  |
| `scripts/gameplay/CyberLaserGrid2D.cs` | 167 | `scripts/gameplay/cyber_laser_grid2_d.gd` |  |
| `scripts/gameplay/CyberNexusMission.cs` | 539 | `scripts/gameplay/cyber_nexus_mission.gd` | written |
| `scripts/gameplay/DubaiSaltPlantMission.cs` | 62 | `scripts/gameplay/dubai_salt_plant_mission.gd` | written |
| `scripts/gameplay/EnglishSpeechCatalog.cs` | 49 | `scripts/gameplay/english_speech_catalog.gd` | written |
| `scripts/gameplay/FoundryForgeMission.cs` | 499 | `scripts/gameplay/foundry_forge_mission.gd` | written |
| `scripts/gameplay/FoundryProgress.cs` | 113 | `scripts/gameplay/foundry_progress.gd` | written |
| `scripts/gameplay/GameManager.cs` | 101 | `scripts/gameplay/game_manager.gd` |  |
| `scripts/gameplay/GenePod.cs` | 146 | `scripts/gameplay/gene_pod.gd` | written |
| `scripts/gameplay/HonoluluPumpingStationMission.cs` | 59 | `scripts/gameplay/honolulu_pumping_station_mission.gd` | written |
| `scripts/gameplay/IFiniteCombatHost.cs` | 28 | `scripts/gameplay/i_finite_combat_host.gd` |  |
| `scripts/gameplay/ILaterMissionProgress.cs` | 14 | `scripts/gameplay/i_later_mission_progress.gd` |  |
| `scripts/gameplay/IsometricLevelObjective.cs` | 132 | `scripts/gameplay/isometric_level_objective.gd` | written |
| `scripts/gameplay/IsometricMission.cs` | 547 | `scripts/gameplay/isometric_mission.gd` | written |
| `scripts/gameplay/IsometricSweepBeam.cs` | 48 | `scripts/gameplay/isometric_sweep_beam.gd` | written |
| `scripts/gameplay/JudgmentDayMission.cs` | 513 | `scripts/gameplay/judgment_day_mission.gd` | written |
| `scripts/gameplay/JudgmentDayProgress.cs` | 139 | `scripts/gameplay/judgment_day_progress.gd` | written |
| `scripts/gameplay/KyotoKamoLocksMission.cs` | 107 | `scripts/gameplay/kyoto_kamo_locks_mission.gd` | written |
| `scripts/gameplay/LaterCodeLevel.cs` | 149 | `scripts/gameplay/later_code_level.gd` | written |
| `scripts/gameplay/LaterEnvironmentView.cs` | 25 | `scripts/gameplay/later_environment_view.gd` | written |
| `scripts/gameplay/LuandaPowerStationMission.cs` | 65 | `scripts/gameplay/luanda_power_station_mission.gd` | written |
| `scripts/gameplay/MissionInterlock2D.cs` | 41 | `scripts/gameplay/mission_interlock2_d.gd` |  |
| `scripts/gameplay/MissionSpeechQueue.cs` | 111 | `scripts/gameplay/mission_speech_queue.gd` | written |
| `scripts/gameplay/MothershipEngineCoreMission.cs` | 50 | `scripts/gameplay/mothership_engine_core_mission.gd` | written |
| `scripts/gameplay/MothershipGrowthSpireMission.cs` | 52 | `scripts/gameplay/mothership_growth_spire_mission.gd` | written |
| `scripts/gameplay/MumbaiViaductGridMission.cs` | 60 | `scripts/gameplay/mumbai_viaduct_grid_mission.gd` | written |
| `scripts/gameplay/NamesDialogue.cs` | 18 | `scripts/gameplay/names_dialogue.gd` | written |
| `scripts/gameplay/NamesProgress.cs` | 57 | `scripts/gameplay/names_progress.gd` | written |
| `scripts/gameplay/NamesWithoutNumbersMission.cs` | 389 | `scripts/gameplay/names_without_numbers_mission.gd` | written |
| `scripts/gameplay/NeonRustMission.cs` | 399 | `scripts/gameplay/neon_rust_mission.gd` | written |
| `scripts/gameplay/NeonRustProgress.cs` | 85 | `scripts/gameplay/neon_rust_progress.gd` | written |
| `scripts/gameplay/NeonRustVisual.cs` | 15 | `scripts/gameplay/neon_rust_visual.gd` | written |
| `scripts/gameplay/NexusProgress.cs` | 127 | `scripts/gameplay/nexus_progress.gd` | written |
| `scripts/gameplay/OptionalArt.cs` | 14 | `scripts/gameplay/optional_art.gd` | written |
| `scripts/gameplay/PalaceMission.cs` | 316 | `scripts/gameplay/palace_mission.gd` | written |
| `scripts/gameplay/PalaceMovingPlatform.cs` | 56 | `scripts/gameplay/palace_moving_platform.gd` | written |
| `scripts/gameplay/PalaceObjective.cs` | 139 | `scripts/gameplay/palace_objective.gd` | written |
| `scripts/gameplay/PalacePlatform.cs` | 251 | `scripts/gameplay/palace_platform.gd` | written |
| `scripts/gameplay/PalaceVaultMission.cs` | 51 | `scripts/gameplay/palace_vault_mission.gd` | written |
| `scripts/gameplay/ProtectedCrossing.cs` | 33 | `scripts/gameplay/protected_crossing.gd` | written |
| `scripts/gameplay/RecoveryTerminal.cs` | 91 | `scripts/gameplay/recovery_terminal.gd` | written |
| `scripts/gameplay/RecruitBeat.cs` | 162 | `scripts/gameplay/recruit_beat.gd` | written |
| `scripts/gameplay/RegistryScanner.cs` | 116 | `scripts/gameplay/registry_scanner.gd` | written |
| `scripts/gameplay/ReservoirSluiceMission.cs` | 51 | `scripts/gameplay/reservoir_sluice_mission.gd` | written |
| `scripts/gameplay/ReykjavikSteamWorksMission.cs` | 51 | `scripts/gameplay/reykjavik_steam_works_mission.gd` | written |
| `scripts/gameplay/RioCableStationMission.cs` | 51 | `scripts/gameplay/rio_cable_station_mission.gd` | written |
| `scripts/gameplay/ShatteredAegisMission.cs` | 363 | `scripts/gameplay/shattered_aegis_mission.gd` | written |
| `scripts/gameplay/SkylineBackdrop.cs` | 110 | `scripts/gameplay/skyline_backdrop.gd` | written |
| `scripts/gameplay/SolarSubstationMission.cs` | 52 | `scripts/gameplay/solar_substation_mission.gd` | written |
| `scripts/gameplay/SpeechPaths.cs` | 19 | `scripts/gameplay/speech_paths.gd` | written |
| `scripts/gameplay/SpireOuterHullMission.cs` | 492 | `scripts/gameplay/spire_outer_hull_mission.gd` | written |
| `scripts/gameplay/SpireProgress.cs` | 129 | `scripts/gameplay/spire_progress.gd` | written |
| `scripts/gameplay/StandInAssets.cs` | 72 | `scripts/gameplay/stand_in_assets.gd` | written |
| `scripts/gameplay/StormObservatoryMission.cs` | 53 | `scripts/gameplay/storm_observatory_mission.gd` | written |
| `scripts/gameplay/StratosDocksMission.cs` | 502 | `scripts/gameplay/stratos_docks_mission.gd` | written |
| `scripts/gameplay/StratosProgress.cs` | 114 | `scripts/gameplay/stratos_progress.gd` | written |
| `scripts/gameplay/SydneyBotanyTerminalMission.cs` | 50 | `scripts/gameplay/sydney_botany_terminal_mission.gd` | written |
| `scripts/gameplay/WildfireArtillery.cs` | 76 | `scripts/gameplay/wildfire_artillery.gd` | written |
| `scripts/gameplay/WildfireBattery.cs` | 93 | `scripts/gameplay/wildfire_battery.gd` | written |
| `scripts/gameplay/WildfireEncounter.cs` | 111 | `scripts/gameplay/wildfire_encounter.gd` | written |
| `scripts/gameplay/WildfireGunner.cs` | 88 | `scripts/gameplay/wildfire_gunner.gd` | written |
| `scripts/gameplay/WildfireProgress.cs` | 40 | `scripts/gameplay/wildfire_progress.gd` | written |
| `scripts/gameplay/WildfireRescueGroup.cs` | 95 | `scripts/gameplay/wildfire_rescue_group.gd` | written |
| `scripts/gameplay/WildfireRound.cs` | 33 | `scripts/gameplay/wildfire_round.gd` | written |
| `scripts/gameplay/WildfireText.cs` | 103 | `scripts/gameplay/wildfire_text.gd` | written |
| `scripts/gameplay/WildfireVisual.cs` | 15 | `scripts/gameplay/wildfire_visual.gd` | written |
| `scripts/input/ControllerGlyphCatalog.cs` | 199 | `scripts/input/controller_glyph_catalog.gd` | written |
| `scripts/input/InputActionDefaults.cs` | 161 | `scripts/input/input_action_defaults.gd` | written |
| `scripts/input/InputGlyphText.cs` | 199 | `scripts/input/input_glyph_text.gd` | written |
| `scripts/input/InputPromptBinding.cs` | 87 | `scripts/input/input_prompt_binding.gd` | written |
| `scripts/input/InputPromptService.cs` | 478 | `scripts/input/input_prompt_service.gd` | written |
| `scripts/main_menu/CharacterSelection.cs` | 789 | `scripts/main_menu/character_selection.gd` | written |
| `scripts/main_menu/GameHome.cs` | 167 | `scripts/main_menu/game_home.gd` | written |
| `scripts/main_menu/MainMenu.cs` | 463 | `scripts/main_menu/main_menu.gd` | written |
| `scripts/main_menu/MenuBackgroundManager.cs` | 19 | `scripts/main_menu/menu_background_manager.gd` | written |
| `scripts/main_menu/MenuInputManager.cs` | 328 | `scripts/main_menu/menu_input_manager.gd` | written |
| `scripts/main_menu/MenuSessionUI.cs` | 317 | `scripts/main_menu/menu_session_ui.gd` | written |
| `scripts/main_menu/MenuSettingsManager.cs` | 496 | `scripts/main_menu/menu_settings_manager.gd` | written |
| `scripts/main_menu/OperativeUpgradeScreen.cs` | 327 | `scripts/main_menu/operative_upgrade_screen.gd` | written |
| `scripts/main_menu/SideMissionsPanel.cs` | 167 | `scripts/main_menu/side_missions_panel.gd` | written |
| `scripts/main_menu/StoryIntro.cs` | 357 | `scripts/main_menu/story_intro.gd` | written |
| `scripts/managers/AuthManager.cs` | 53 | `scripts/managers/auth_manager.gd` | written |
| `scripts/managers/CampaignProgress.cs` | 73 | `scripts/managers/campaign_progress.gd` | written |
| `scripts/managers/CampaignSettlement.cs` | 58 | `scripts/managers/campaign_settlement.gd` | written |
| `scripts/managers/CharacterProgressionManager.cs` | 616 | `scripts/managers/character_progression_manager.gd` | written |
| `scripts/managers/CombatSoundManager.cs` | 99 | `scripts/managers/combat_sound_manager.gd` |  |
| `scripts/managers/GdGain.cs` | 25 | `scripts/managers/gd_gain.gd` |  |
| `scripts/managers/LevelCatalog.cs` | 74 | `scripts/managers/level_catalog.gd` | written |
| `scripts/managers/LevelCatalogBridge.cs` | 41 | `scripts/managers/level_catalog_bridge.gd` |  |
| `scripts/managers/LocalSaveStore.cs` | 166 | `scripts/managers/local_save_store.gd` | written |
| `scripts/managers/LocaleCatalog.cs` | 49 | `scripts/managers/locale_catalog.gd` | written |
| `scripts/managers/LocaleService.cs` | 68 | `scripts/managers/locale_service.gd` | written |
| `scripts/managers/LocalizedTemplate.cs` | 14 | `scripts/managers/localized_template.gd` | written |
| `scripts/managers/NeonPulseManager.cs` | 47 | `scripts/managers/neon_pulse_manager.gd` |  |
| `scripts/managers/OperativeRoster.cs` | 148 | `scripts/managers/operative_roster.gd` | written |
| `scripts/managers/SaveStore.cs` | 297 | `scripts/managers/save_store.gd` | written |
| `scripts/managers/SessionManager.cs` | 275 | `scripts/managers/session_manager.gd` | written |
| `scripts/managers/UISoundManager.cs` | 168 | `scripts/managers/ui_sound_manager.gd` | written |
| `scripts/testing/AegisArrivalSnapshotProbe.cs` | 17 | `scripts/testing/aegis_arrival_snapshot_probe.gd` |  |
| `scripts/testing/ArrivalSnapshotProbe.cs` | 17 | `scripts/testing/arrival_snapshot_probe.gd` |  |
| `scripts/ui/ActIIEndScreen.cs` | 376 | `scripts/ui/act_ii_end_screen.gd` | written |
| `scripts/ui/ActIIIStartScreen.cs` | 366 | `scripts/ui/act_iii_start_screen.gd` | written |
| `scripts/ui/ActIIOpening.cs` | 232 | `scripts/ui/act_ii_opening.gd` | written |
| `scripts/ui/ActIIStage.cs` | 275 | `scripts/ui/act_ii_stage.gd` | written |
| `scripts/ui/ApexBastionAftermath.cs` | 303 | `scripts/ui/apex_bastion_aftermath.gd` | written |
| `scripts/ui/ApexBastionAftermathStage.cs` | 348 | `scripts/ui/apex_bastion_aftermath_stage.gd` | written |
| `scripts/ui/ApexBastionIntro.cs` | 320 | `scripts/ui/apex_bastion_intro.gd` | written |
| `scripts/ui/ApexBastionStage.cs` | 382 | `scripts/ui/apex_bastion_stage.gd` | written |
| `scripts/ui/CampaignArtwork.cs` | 187 | `scripts/ui/campaign_artwork.gd` | written |
| `scripts/ui/CampaignCredits.cs` | 125 | `scripts/ui/campaign_credits.gd` | written |
| `scripts/ui/CinematicOwnership.cs` | 50 | `scripts/ui/cinematic_ownership.gd` | written |
| `scripts/ui/ConcreteWildfireIntro.cs` | 188 | `scripts/ui/concrete_wildfire_intro.gd` | written |
| `scripts/ui/CyberButton.cs` | 426 | `scripts/ui/cyber_button.gd` | written |
| `scripts/ui/CyberCircularSpinner.cs` | 60 | `scripts/ui/cyber_circular_spinner.gd` | written |
| `scripts/ui/CyberCombatHud.cs` | 305 | `scripts/ui/cyber_combat_hud.gd` | written |
| `scripts/ui/CyberDialogueBubble.cs` | 361 | `scripts/ui/cyber_dialogue_bubble.gd` | written |
| `scripts/ui/CyberDropdown.cs` | 358 | `scripts/ui/cyber_dropdown.gd` | written |
| `scripts/ui/CyberGraveAftermath.cs` | 302 | `scripts/ui/cyber_grave_aftermath.gd` | written |
| `scripts/ui/CyberGraveAftermathStage.cs` | 366 | `scripts/ui/cyber_grave_aftermath_stage.gd` | written |
| `scripts/ui/CyberGraveIntro.cs` | 299 | `scripts/ui/cyber_grave_intro.gd` | written |
| `scripts/ui/CyberGraveStage.cs` | 394 | `scripts/ui/cyber_grave_stage.gd` | written |
| `scripts/ui/CyberNexusAftermath.cs` | 333 | `scripts/ui/cyber_nexus_aftermath.gd` | written |
| `scripts/ui/CyberNexusAftermathStage.cs` | 423 | `scripts/ui/cyber_nexus_aftermath_stage.gd` | written |
| `scripts/ui/CyberNexusIntro.cs` | 322 | `scripts/ui/cyber_nexus_intro.gd` | written |
| `scripts/ui/CyberNexusStage.cs` | 426 | `scripts/ui/cyber_nexus_stage.gd` | written |
| `scripts/ui/CyberVictoryScorecard.cs` | 302 | `scripts/ui/cyber_victory_scorecard.gd` | written |
| `scripts/ui/DialogueUI.cs` | 97 | `scripts/ui/dialogue_ui.gd` | written |
| `scripts/ui/FoundryForgeAftermath.cs` | 306 | `scripts/ui/foundry_forge_aftermath.gd` | written |
| `scripts/ui/FoundryForgeAftermathStage.cs` | 447 | `scripts/ui/foundry_forge_aftermath_stage.gd` | written |
| `scripts/ui/FoundryForgeIntro.cs` | 311 | `scripts/ui/foundry_forge_intro.gd` | written |
| `scripts/ui/FoundryForgeStage.cs` | 404 | `scripts/ui/foundry_forge_stage.gd` | written |
| `scripts/ui/GameOverUI.cs` | 41 | `scripts/ui/game_over_ui.gd` |  |
| `scripts/ui/InputBootstrap.cs` | 8 | `scripts/ui/input_bootstrap.gd` | written |
| `scripts/ui/JudgmentDayAftermath.cs` | 329 | `scripts/ui/judgment_day_aftermath.gd` | written |
| `scripts/ui/JudgmentDayAftermathStage.cs` | 314 | `scripts/ui/judgment_day_aftermath_stage.gd` | written |
| `scripts/ui/JudgmentDayIntro.cs` | 328 | `scripts/ui/judgment_day_intro.gd` | written |
| `scripts/ui/JudgmentDayStage.cs` | 333 | `scripts/ui/judgment_day_stage.gd` | written |
| `scripts/ui/LoadingScreen.cs` | 210 | `scripts/ui/loading_screen.gd` | written |
| `scripts/ui/MissionSummaryUI.cs` | 36 | `scripts/ui/mission_summary_ui.gd` |  |
| `scripts/ui/NamesWithoutNumbersAftermath.cs` | 222 | `scripts/ui/names_without_numbers_aftermath.gd` | written |
| `scripts/ui/NamesWithoutNumbersAftermathStage.cs` | 363 | `scripts/ui/names_without_numbers_aftermath_stage.gd` | written |
| `scripts/ui/NeonRustAftermath.cs` | 207 | `scripts/ui/neon_rust_aftermath.gd` | written |
| `scripts/ui/NeonRustAftermathStage.cs` | 131 | `scripts/ui/neon_rust_aftermath_stage.gd` | written |
| `scripts/ui/NeonRustIntro.cs` | 205 | `scripts/ui/neon_rust_intro.gd` | written |
| `scripts/ui/NeonRustStage.cs` | 146 | `scripts/ui/neon_rust_stage.gd` | written |
| `scripts/ui/SegmentedStatBar.cs` | 97 | `scripts/ui/segmented_stat_bar.gd` | written |
| `scripts/ui/ShatteredAegisIntro.cs` | 209 | `scripts/ui/shattered_aegis_intro.gd` | written |
| `scripts/ui/ShatteredAegisStage.cs` | 163 | `scripts/ui/shattered_aegis_stage.gd` | written |
| `scripts/ui/ShogunArtPreview.cs` | 134 | `scripts/ui/shogun_art_preview.gd` | written |
| `scripts/ui/SpireOuterHullAftermath.cs` | 313 | `scripts/ui/spire_outer_hull_aftermath.gd` | written |
| `scripts/ui/SpireOuterHullAftermathStage.cs` | 445 | `scripts/ui/spire_outer_hull_aftermath_stage.gd` | written |
| `scripts/ui/SpireOuterHullIntro.cs` | 334 | `scripts/ui/spire_outer_hull_intro.gd` | written |
| `scripts/ui/SpireOuterHullStage.cs` | 331 | `scripts/ui/spire_outer_hull_stage.gd` | written |
| `scripts/ui/SquadStrip.cs` | 88 | `scripts/ui/squad_strip.gd` | written |
| `scripts/ui/StratosDocksAftermath.cs` | 285 | `scripts/ui/stratos_docks_aftermath.gd` | written |
| `scripts/ui/StratosDocksAftermathStage.cs` | 327 | `scripts/ui/stratos_docks_aftermath_stage.gd` | written |
| `scripts/ui/StratosDocksIntro.cs` | 324 | `scripts/ui/stratos_docks_intro.gd` | written |
| `scripts/ui/StratosDocksStage.cs` | 397 | `scripts/ui/stratos_docks_stage.gd` | written |
| `scripts/ui/TitleLogo.cs` | 29 | `scripts/ui/title_logo.gd` | written |
| `scripts/ui/TokyoRemembers.cs` | 181 | `scripts/ui/tokyo_remembers.gd` | written |
| `scripts/ui/TokyoStage.cs` | 128 | `scripts/ui/tokyo_stage.gd` | written |
| `scripts/ui/WildfireAftermath.cs` | 204 | `scripts/ui/wildfire_aftermath.gd` | written |
| `scripts/ui/WildfireAftermathStage.cs` | 143 | `scripts/ui/wildfire_aftermath_stage.gd` | written |
| `scripts/ui/WildfireStage.cs` | 127 | `scripts/ui/wildfire_stage.gd` | written |
| `scripts/ui/touch/TouchActionButton.cs` | 138 | `scripts/ui/touch/touch_action_button.gd` | written |
| `scripts/ui/touch/TouchControls.cs` | 310 | `scripts/ui/touch/touch_controls.gd` | written |
| `scripts/ui/touch/TouchLayout.cs` | 124 | `scripts/ui/touch/touch_layout.gd` | written |
| `scripts/world/AccessibilityProfile.cs` | 98 | `scripts/world/accessibility_profile.gd` | written |
| `scripts/world/CampaignProgressionState.cs` | 316 | `scripts/world/campaign_progression_state.gd` | written |
| `scripts/world/DistrictState.cs` | 99 | `scripts/world/district_state.gd` | written |
| `scripts/world/EndgameContentCatalog.cs` | 245 | `scripts/world/endgame_content_catalog.gd` | written |
| `scripts/world/ExplorationPlayer.cs` | 326 | `scripts/world/exploration_player.gd` | written |
| `scripts/world/NeoKyotoWorld.cs` | 1064 | `scripts/world/neo_kyoto_world.gd` | written |
| `scripts/world/QuestModels.cs` | 107 | `scripts/world/quest_models.gd` | written |
| `scripts/world/SideMissionList.cs` | 47 | `scripts/world/side_mission_list.gd` | written |
| `scripts/world/WorldCatalog.cs` | 120 | `scripts/world/world_catalog.gd` | written |
| `scripts/world/WorldChunkView.cs` | 79 | `scripts/world/world_chunk_view.gd` | written |
| `scripts/world/WorldContentCatalog.cs` | 669 | `scripts/world/world_content_catalog.gd` | written |
| `scripts/world/WorldConversationPanel.cs` | 145 | `scripts/world/world_conversation_panel.gd` | written |
| `scripts/world/WorldDefinition.cs` | 228 | `scripts/world/world_definition.gd` | written |
| `scripts/world/WorldDialogueCatalog.cs` | 47 | `scripts/world/world_dialogue_catalog.gd` | written |
| `scripts/world/WorldEncounterController.cs` | 123 | `scripts/world/world_encounter_controller.gd` | written |
| `scripts/world/WorldGeneration.cs` | 78 | `scripts/world/world_generation.gd` | written |
| `scripts/world/WorldHostile.cs` | 139 | `scripts/world/world_hostile.gd` | written |
| `scripts/world/WorldMap.cs` | 173 | `scripts/world/world_map.gd` | written |
| `scripts/world/WorldNavigation.cs` | 43 | `scripts/world/world_navigation.gd` | written |
| `scripts/world/WorldPerformanceBudget.cs` | 66 | `scripts/world/world_performance_budget.gd` | written |
| `scripts/world/WorldQuestRules.cs` | 108 | `scripts/world/world_quest_rules.gd` | written |
| `scripts/world/WorldSave.cs` | 318 | `scripts/world/world_save.gd` | written |
| `scripts/world/WorldText.cs` | 8 | `scripts/world/world_text.gd` | written |
| `scripts/world/WorldTransactionService.cs` | 195 | `scripts/world/world_transaction_service.gd` | written |
| `scripts/world/cities/BeirutCity.cs` | 76 | `scripts/world/cities/beirut_city.gd` | written |
| `scripts/world/cities/CityBuilder.cs` | 167 | `scripts/world/cities/city_builder.gd` | written |
| `scripts/world/cities/DubaiCity.cs` | 74 | `scripts/world/cities/dubai_city.gd` | written |
| `scripts/world/cities/HonoluluCity.cs` | 74 | `scripts/world/cities/honolulu_city.gd` | written |
| `scripts/world/cities/KyotoCity.cs` | 172 | `scripts/world/cities/kyoto_city.gd` | written |
| `scripts/world/cities/LuandaCity.cs` | 74 | `scripts/world/cities/luanda_city.gd` | written |
| `scripts/world/cities/MothershipCity.cs` | 76 | `scripts/world/cities/mothership_city.gd` | written |
| `scripts/world/cities/MumbaiCity.cs` | 74 | `scripts/world/cities/mumbai_city.gd` | written |
| `scripts/world/cities/ReykjavikCity.cs` | 73 | `scripts/world/cities/reykjavik_city.gd` | written |
| `scripts/world/cities/RioCity.cs` | 73 | `scripts/world/cities/rio_city.gd` | written |
| `scripts/world/cities/SydneyCity.cs` | 73 | `scripts/world/cities/sydney_city.gd` | written |
