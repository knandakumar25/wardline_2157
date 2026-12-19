# Side missions: what was changed and why

This note describes the uncommitted change to the Wardline 2157 repository (root `C:\Users\karthiknk21\Desktop\Projects\axiom_force_unity`). It covers every changed file except unrelated Editor churn (font assets, package manifest, ProjectVersion, DefaultVolumeProfile). Reviewers should read the changed files listed at the end.

## Problem

The game has a 12-mission story. The owner wants extra levels that are not part of the story: side missions the player can choose. The game already has "operations": short side-scrolling levels started from a terminal in the open world. Ten places have one operation each, built from one template (climb, destroy the control beacon, reach the exit). Los Angeles lists 16 operations in a catalog, but their scenes did not exist, so none could be started.

Two defects were found. Finishing an operation never paid its reward, and it always saved the clear into the Los Angeles record, even for another city's operation.

## What the owner decided

- Add 6 new side levels, not 26. Four are in Los Angeles, taken from the existing catalog entries (the other 12 stay unbuilt). Two are second operations in other places, chosen at random: Beirut and the Xelthara Mothership.
- All 6 use the existing template. No new mechanics.
- The levels start from open-world terminals (unchanged) and from a new "Side missions" list on the mission select screen.
- They do not change story progress.

## Behaviour

- Los Angeles offers four playable operations: Reservoir Sluice Defense, Storm Observatory Raid, Palace Vault Reclamation, Solar Substation Purge. Each has a terminal in the open world and a scene in `Scenes/Gameplay`.
- Beirut and the Mothership each have a second operation (`op_beirut_2`, `op_mothership_2`) with its own terminal, placed beside a different district hub.
- Finishing a level pays the first-clear Sparks once, then a small number of credits on repeats (the existing limit stays), and saves the clear in the record of the city that owns the level. The reward step uses a receipt token, so a retry cannot pay twice.
- The mission select screen has a "Side missions" button. It opens a panel listing every level the player can start. A level is listed only if Mission 1 is cleared, its place is open (late-game places open after Mission 12; operative-locked places once that operative has joined) and the player has visited the place (its save record exists). Each row shows the level, its place and either its clear count or "New" with the Sparks reward.
- Choosing a row saves which city the world resumes in, then loads the level. After the level the player returns to the open world in that city.
- With no campaign slot (preview play) the panel shows an empty-list line.
- Export is now Windows only. The Linux, Android, macOS and iOS targets were removed from `unity-export/export.ps1`, its README and `BuildScript.cs`.
- Five new interface strings were added in 17 languages. The wording is not checked by native speakers. Level, city and quest names stay English, as for the existing cities.

## Known gaps

- No level or screen has been hand-played. Levels that pass tests can still be unbeatable or boring.
- The screen test covers only the empty list.
- The 12 other Los Angeles operations have no scenes and are never offered.
- The unsaved preview mode (no campaign slot) is not covered by the list.
- Full test suite not run for this change.

## Detailed Implementation Plan

### Second operation in a place
`CityBuilder.cs`: new record `OperationSpec(Name, Family, District, Scene)`. `CitySpec` gets a last parameter `SecondOperation` (default null). A private `Operations(spec)` builds the list: the first operation keeps id `op_{city}`; the second gets id `op_{city}_2` and a terminal at `HubPoint(district, 0, 60)`. `BeirutCity.cs` and `MothershipCity.cs` pass a `SecondOperation`.

### Los Angeles operations
`WorldContentCatalog.cs`: the four built catalog entries' scene paths changed from `app://scenes/world/side_ops/*` to `app://scenes/gameplay/*_op.scene`; new `BuiltSideOperationIds` set. `WorldCatalog.cs`: Los Angeles content now returns the catalog operations whose id is in that set (was an empty array).

### Level classes and scenes
Six small subclasses of `BeaconOperationMission` in `Scripts/Runtime/gameplay/`, each with its own platform layout and text: `ReservoirSluiceMission`, `StormObservatoryMission`, `PalaceVaultMission`, `SolarSubstationMission`, `BeirutCedarDepotMission`, `MothershipGrowthSpireMission`. `Editor/Phase14Scenes.cs` lists six new scenes; running `Phase14Scenes.BuildAll` creates the scene files and registers them in `ProjectSettings/EditorBuildSettings.asset`. The builder also rewrites 12 existing scenes; those were restored with `git checkout`.

### Reward and save fix
`CityOperationMission.SaveRewardAsync` now calls `WorldTransactionService.CompleteOperationAsync(session, OperationId, token, activeOperative)`. That method looks up the owning city, rejects an unvisited city, pays the reward from `OperationReward`, and writes the clear into that city's record in one slot commit.

### List rules
`SideMissionList.Entries(homeRecord, isRecruited, recordOf)` in `Scripts/Core/world/SideMissionList.cs` is pure logic with no engine or save access. It returns one `SideMissionEntry(City, Operation, Clears)` per listed operation.

### Save helpers
`WorldSave.cs` (`WorldStorage`): `LoadAllRecordsAsync(session)` reads the Los Angeles record and each other city's record from one slot snapshot (null when never visited). `SelectCityForOperationAsync(session, city)` sets `CurrentCity` on the Los Angeles record (null for Los Angeles) in one slot transaction and changes nothing else.

### Screen
`LevelCatalogBridge.cs`: `LoadSideMissionsAsync()` and `SelectSideMissionAsync(entry)` (saves the resume city, prepares the squad, returns the scene path). New `FrontEndSideMissions.cs` builds the button (lower right) and a modal panel in code. `FrontEndSelectors.cs` calls `FrontEndSideMissions.Bind` from the mission select screen.

### Translations
Five keys appended to the translations CSV, `docs/localization/authoring.tsv` and `docs/localization/original_english_catalog.json`.

### Export
`unity-export/export.ps1` accepts only `windows`. `BuildScript.PerformBuild` throws unless the active target is Windows 64. README text updated.

### Tests
`SideMissionsTests` (EditMode, 9), `SideMissionsSaveTests` (EditMode, 4), `SideMissionsScreenTests` (PlayMode, 1). Older tests changed: `Phase14SceneTests` (six new scene cases), `WorldExpansionPhase2Tests` and `WorldExpansionPhase3Tests` (accept `scenes/gameplay` paths). Ran and passed with 0 console errors: those plus `AllCitiesTests`, `KyotoCityTests`, `KyotoSaveTests`, `WorldExpansionTests`, `Phase8PrefabTests`, `LocaleCatalogTests`, `Phase7ReferenceTests`, PlayMode `Phase15LevelSelectionTests`, `Phase14WorldTests`, `Phase15LocalizationTests`.

## Changed files (the reading list for reviewers)

Code: `AxiomForce/Assets/AxiomForce/Editor/BuildScript.cs`, `Editor/Phase14Scenes.cs`, `Scripts/Core/world/WorldCatalog.cs`, `WorldContentCatalog.cs`, `WorldSave.cs`, `SideMissionList.cs` (new), `Scripts/Core/world/cities/BeirutCity.cs`, `CityBuilder.cs`, `MothershipCity.cs`, `Scripts/Runtime/FrontEndSelectors.cs`, `FrontEndSideMissions.cs` (new), `LevelCatalogBridge.cs`, `Scripts/Runtime/gameplay/CityOperationMission.cs` and the six new level classes.
Tests: `Tests/EditMode/Core/SideMissionsTests.cs`, `SideMissionsSaveTests.cs`, `WorldExpansionPhase2Tests.cs`, `WorldExpansionPhase3Tests.cs`, `Tests/EditMode/Phase14SceneTests.cs`, `Tests/PlayMode/SideMissionsScreenTests.cs`.
Other: `unity-export/export.ps1`, `unity-export/README.md`, `README.md`, `docs/localization/authoring.tsv`, `docs/localization/original_english_catalog.json`, the translations CSV, `AxiomForce/ProjectSettings/EditorBuildSettings.asset`, and six new scenes under `Scenes/Gameplay/`.
