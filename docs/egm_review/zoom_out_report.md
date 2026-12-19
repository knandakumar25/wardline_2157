# Goldfish Review Report: Stage 5 (Initial Zoom Out)

**Target:** `docs/egm_review/side_missions_design.md` (lines 1-73)

Reviewers ran as general-purpose subagents that read the persona files (the registered `egm:` reviewer types are not available until a new session). They are not isolated from the project's `CLAUDE.md`.

## Reviewer Status

| Reviewer | Status |
| --- | --- |
| `egm-zoom-out` | completed (did not read the six new level classes, the tests, `Phase14Scenes.cs` or `export.ps1` in full) |
| `egm-inventive-catalyst` | completed (did not read `BuildScript.cs`, `export.ps1`, `CityBuilder.cs`, `FrontEndSideMissions.cs` or the catalog files) |

No Blockers were reported by either reviewer.

## Major

### 1. The resume city is saved before a level starts (inventive-catalyst)
`LevelCatalogBridge.SelectSideMissionAsync` writes `CurrentCity` into the Los Angeles record before the level loads (`LevelCatalogBridge.cs:93-103`, `WorldSave.cs:221-232`). A player who backs out, crashes or hits a failed scene load keeps the changed city. The write also happens before the stale-selection check at `LevelCatalogBridge.cs:100`. Suggested: keep the launch city in memory and write it in the same commit as the clear in `CompleteOperationAsync`. Liability: a crash mid-level resumes at the old city; terminal launches need the in-memory value to be optional.

### 2. Rejected clears loop on "Retry" forever (inventive-catalyst)
`CityOperationMission.SaveRewardAsync` treats every non-success status the same. `PrerequisitesNotMet` ("City has not been visited") or `InvalidOperation` can never succeed on retry, but the panel offers Retry only (`CityOperationMission.cs:96-126`). The player has no way out of the results panel. Suggested: treat those statuses as final, show a distinct message and let the player Return. The design note's "a retry cannot pay twice" also depends on the per-run token, which is not stated.

### 3. Windows-only export is unrelated to side missions and unexplained (zoom-out)
The note never gives the reason. `BuildScript.PerformBuild` now throws for every non-Windows target and drops the Android `.aab` handling. Project rules require the app-store check before any Android or iOS export, so removing those targets is store-relevant. Suggested: record the owner's decision (2026-12-18) in the note or split it into its own change.

### 4. Reward fix is bundled with the levels and its test is not named (zoom-out)
The note should say whether the 10 existing city operations were already broken. It also lists no test for the fix. (Elephant note: `KyotoSaveTests.OperationRewardIsPaidOncePerTokenAndLeavesCampaignLevelAlone` and `SideMissionsSaveTests` cover the service call, but no test runs `CityOperationMission.SaveRewardAsync` itself.)

### 5. Hand-kept allow-list for Los Angeles operations (zoom-out)
`WorldContentCatalog.BuiltSideOperationIds` filters a 16-entry catalog that still says "Exactly 16 operations", while only 4 are offered; the other 12 keep dead scene paths. Each future level needs three edits (scene path, allow-list, scene build list). Suggested: a `Built` flag on `SideOperationDefinition`, or removing unbuilt entries, plus a test that every offered operation's scene exists (`SideMissionsTests.EveryOperationSceneFileExists` already checks this for offered operations).

### 6. `SecondOperation` is a one-off shape (zoom-out)
`CitySpec` has four flat first-operation fields; the new nested optional record and the `op_{city}_2` id rule cap places at two. A cleaner shape is `Operations: OperationSpec[]`, which is a larger change. The note should say why the smaller one was chosen.

### 7. Preview play has no list (zoom-out)
With no campaign slot the panel is always empty. The note lists this as a gap, not a decision.

### 8. The visibility rule lives in three places and swallows read errors (zoom-out, inventive-catalyst)
`SideMissionList.Entries`, `CityRegistry.IsOpen` and the record-exists check, plus `CompleteOperationAsync`'s own visited check. `WorldStorage.LoadAllRecordsAsync` turns an unreadable city record (`InvalidOperationException`) into "never visited", so a damaged record silently hides that city's levels. Suggested: one shared predicate, and a log line or a "some places could not be read" message.

## Nit
- The behaviour and implementation sections repeat the reward rules.
- The "random" choice of Beirut and the Mothership has no design reason; the Mothership level appears only after Mission 12.
- "The existing limit" on repeat credits is not given as a figure.
- The note says five strings, but the panel also shows the empty-list line and "Save failed. Retry to continue."; check each is in the translations (the five new keys include the empty-list line; the save-failed line already existed).
- `ProjectVersion.txt` and the package manifest changed and are not "unrelated" in effect; say what changed.
- `Phase14Scenes.BuildAll` rewrites 12 existing scenes, which is restored by hand; note as follow-up.
- Only the empty-list screen path, not the selection path, the stale-selection branch or the pre-launch save write, is tested.
- The note does not say why the owner wants side levels or what "done" means beyond "tests pass".
